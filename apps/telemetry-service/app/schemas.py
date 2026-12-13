from typing import Literal
from uuid import UUID

from pydantic import AwareDatetime, BaseModel, ConfigDict, FiniteFloat
from pydantic.alias_generators import to_camel


class CamelModel(BaseModel):
    model_config = ConfigDict(alias_generator=to_camel, populate_by_name=True)


class TelemetryReceived(CamelModel):
    """Data of the telemetry.received message."""

    device_id: UUID
    home_id: UUID
    capability: str
    value: FiniteFloat
    unit: str
    measured_at: AwareDatetime


class TelemetryEnvelope(CamelModel):
    message_id: UUID
    type: Literal["telemetry.received"]
    occurred_at: AwareDatetime
    data: TelemetryReceived


class LatestReading(CamelModel):
    capability: str
    value: float
    unit: str
    measured_at: AwareDatetime


class LatestReadings(CamelModel):
    device_id: UUID
    readings: list[LatestReading]


class HistoryReading(CamelModel):
    value: float
    measured_at: AwareDatetime


class ReadingsHistory(CamelModel):
    device_id: UUID
    capability: str
    unit: str | None
    readings: list[HistoryReading]
    has_more: bool
