from collections.abc import Sequence
from datetime import datetime
from uuid import UUID

from sqlalchemy import Engine, exists, select, text
from sqlalchemy.dialects.postgresql import insert
from sqlalchemy.orm import Session

from .models import Base, TelemetryData


class TelemetryRepository:
    def __init__(self, engine: Engine) -> None:
        self._engine = engine

    def create_schema(self) -> None:
        with self._engine.begin() as connection:
            connection.execute(text("CREATE EXTENSION IF NOT EXISTS timescaledb"))
            Base.metadata.create_all(connection)
            connection.execute(
                text("SELECT create_hypertable('telemetry_data', by_range('measured_at'), if_not_exists => TRUE)")
            )

    def save(self, values: dict) -> bool:
        """Returns False if this reading is already saved."""
        statement = insert(TelemetryData).values(**values).on_conflict_do_nothing()
        with self._engine.begin() as connection:
            return connection.execute(statement).rowcount > 0

    def has_readings(self, device_id: UUID) -> bool:
        with Session(self._engine) as session:
            return bool(session.scalar(select(exists().where(TelemetryData.device_id == device_id))))

    def latest(self, device_id: UUID) -> Sequence[TelemetryData]:
        statement = (
            select(TelemetryData)
            .distinct(TelemetryData.capability_code)
            .where(TelemetryData.device_id == device_id)
            .order_by(TelemetryData.capability_code, TelemetryData.measured_at.desc())
        )
        with Session(self._engine) as session:
            return session.scalars(statement).all()

    def history(
        self, device_id: UUID, capability: str, start: datetime, end: datetime, limit: int
    ) -> Sequence[TelemetryData]:
        statement = (
            select(TelemetryData)
            .where(
                TelemetryData.device_id == device_id,
                TelemetryData.capability_code == capability,
                TelemetryData.measured_at >= start,
                TelemetryData.measured_at < end,
            )
            .order_by(TelemetryData.measured_at.desc())
            .limit(limit)
        )
        with Session(self._engine) as session:
            return session.scalars(statement).all()
