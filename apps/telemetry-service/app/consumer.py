import logging
import threading

from confluent_kafka import Consumer, KafkaException
from pydantic import ValidationError
from sqlalchemy.exc import OperationalError, SQLAlchemyError

from .schemas import TelemetryEnvelope
from .services import TelemetryProcessor

logger = logging.getLogger("telemetry.consumer")

TOPIC = "telemetry"
RETRY_SECONDS = 2


class TelemetryConsumer:
    """Reads telemetry.received messages in a background thread."""

    def __init__(self, brokers: str, processor: TelemetryProcessor) -> None:
        self._processor = processor
        self._stopped = threading.Event()
        self._thread = threading.Thread(target=self._run, name="telemetry-consumer", daemon=True)
        self._consumer = Consumer(
            {
                "bootstrap.servers": brokers,
                "group.id": "telemetry-service",
                "auto.offset.reset": "earliest",
                "enable.auto.commit": False,
            }
        )

    def start(self) -> None:
        self._thread.start()

    def stop(self) -> None:
        self._stopped.set()
        self._thread.join(timeout=10)

    def _run(self) -> None:
        self._consumer.subscribe([TOPIC])
        try:
            while not self._stopped.is_set():
                message = self._consumer.poll(1.0)
                if message is None:
                    continue
                if message.error():
                    logger.warning("Kafka error: %s", message.error())
                    continue
                if not self._handle(message.value()):
                    continue
                try:
                    self._consumer.commit(message, asynchronous=False)
                except KafkaException as error:
                    logger.warning("Failed to commit, the message may come again: %s", error)
        finally:
            self._consumer.close()

    def _handle(self, payload: bytes) -> bool:
        """Returns True when the message can be committed."""
        try:
            envelope = TelemetryEnvelope.model_validate_json(payload or b"")
        except ValidationError as error:
            logger.error("Skipped an invalid message: %s", error)
            return True

        while not self._stopped.is_set():
            try:
                saved = self._processor.process(envelope)
                logger.info("%s a reading of device %s", "Saved" if saved else "Skipped", envelope.data.device_id)
                return True
            except OperationalError as error:
                logger.error("Failed to save a reading, retrying: %s", error)
                self._stopped.wait(RETRY_SECONDS)
            except SQLAlchemyError as error:
                logger.error("Skipped a reading that cannot be saved: %s", error)
                return True
        return False
