from datetime import datetime
from uuid import UUID

from sqlalchemy import DateTime, Double
from sqlalchemy.orm import DeclarativeBase, Mapped, mapped_column


class Base(DeclarativeBase):
    pass


class TelemetryData(Base):
    __tablename__ = "telemetry_data"

    device_id: Mapped[UUID] = mapped_column(primary_key=True)
    capability_code: Mapped[str] = mapped_column(primary_key=True)
    measured_at: Mapped[datetime] = mapped_column(DateTime(timezone=True), primary_key=True)
    home_id: Mapped[UUID]
    value: Mapped[float] = mapped_column(Double)
    unit: Mapped[str]
    received_at: Mapped[datetime] = mapped_column(DateTime(timezone=True))
