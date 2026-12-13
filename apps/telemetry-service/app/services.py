from datetime import datetime
from uuid import UUID

from .repository import TelemetryRepository
from .schemas import HistoryReading, LatestReading, LatestReadings, ReadingsHistory, TelemetryEnvelope


class ReadingsNotFoundError(Exception):
    pass


class InvalidPeriodError(Exception):
    pass


class TelemetryProcessor:
    """Saves readings. A reading that comes twice is saved once."""

    def __init__(self, repository: TelemetryRepository) -> None:
        self._repository = repository

    def process(self, message: TelemetryEnvelope) -> bool:
        data = message.data
        return self._repository.save(
            {
                "device_id": data.device_id,
                "capability_code": data.capability,
                "measured_at": data.measured_at,
                "home_id": data.home_id,
                "value": data.value,
                "unit": data.unit,
                "received_at": message.occurred_at,
            }
        )


class TelemetryQuery:
    """Reads the latest readings and the history."""

    def __init__(self, repository: TelemetryRepository) -> None:
        self._repository = repository

    def latest(self, device_id: UUID) -> LatestReadings:
        rows = self._repository.latest(device_id)
        if not rows:
            raise ReadingsNotFoundError
        return LatestReadings(
            device_id=device_id,
            readings=[
                LatestReading(
                    capability=row.capability_code, value=row.value, unit=row.unit, measured_at=row.measured_at
                )
                for row in rows
            ],
        )

    def history(self, device_id: UUID, capability: str, start: datetime, end: datetime, limit: int) -> ReadingsHistory:
        if start >= end:
            raise InvalidPeriodError
        # One extra row shows whether there are older readings
        rows = self._repository.history(device_id, capability, start, end, limit + 1)
        if not rows and not self._repository.has_readings(device_id):
            raise ReadingsNotFoundError
        return ReadingsHistory(
            device_id=device_id,
            capability=capability,
            unit=rows[0].unit if rows else None,
            readings=[HistoryReading(value=row.value, measured_at=row.measured_at) for row in rows[:limit]],
            has_more=len(rows) > limit,
        )
