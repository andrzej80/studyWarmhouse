import logging
import os
from contextlib import asynccontextmanager
from typing import Annotated
from uuid import UUID

from fastapi import FastAPI, Query, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import AwareDatetime
from sqlalchemy import create_engine

from .consumer import TelemetryConsumer
from .repository import TelemetryRepository
from .schemas import LatestReadings, ReadingsHistory
from .services import InvalidPeriodError, ReadingsNotFoundError, TelemetryProcessor, TelemetryQuery

logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(name)s: %(message)s")

repository = TelemetryRepository(create_engine(os.environ["DATABASE_URL"], pool_pre_ping=True))
query = TelemetryQuery(repository)


@asynccontextmanager
async def lifespan(_: FastAPI):
    repository.create_schema()
    consumer = TelemetryConsumer(os.environ["KAFKA_BROKERS"], TelemetryProcessor(repository))
    consumer.start()
    yield
    consumer.stop()


app = FastAPI(title="Telemetry service", lifespan=lifespan)


@app.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


@app.get("/api/v1/telemetry/devices/{device_id}/latest")
def get_latest_readings(device_id: UUID) -> LatestReadings:
    return query.latest(device_id)


@app.get("/api/v1/telemetry/devices/{device_id}/history")
def get_readings_history(
    device_id: UUID,
    capability: str,
    start: Annotated[AwareDatetime, Query(alias="from")],
    end: Annotated[AwareDatetime, Query(alias="to")],
    limit: Annotated[int, Query(ge=1, le=1000)] = 100,
) -> ReadingsHistory:
    return query.history(device_id, capability, start, end, limit)


def error(status: int, code: str, message: str) -> JSONResponse:
    return JSONResponse(status_code=status, content={"code": code, "message": message})


@app.exception_handler(RequestValidationError)
def handle_validation_error(_: Request, __: RequestValidationError) -> JSONResponse:
    return error(400, "bad_request", "Одно из полей в неверном формате")


@app.exception_handler(InvalidPeriodError)
def handle_invalid_period(_: Request, __: InvalidPeriodError) -> JSONResponse:
    return error(400, "bad_request", "from должно быть раньше to")


@app.exception_handler(ReadingsNotFoundError)
def handle_not_found(_: Request, __: ReadingsNotFoundError) -> JSONResponse:
    return error(404, "readings_not_found", "Показания устройства не найдены")


@app.exception_handler(Exception)
def handle_internal_error(_: Request, __: Exception) -> JSONResponse:
    return error(500, "internal_error", "Внутренняя ошибка сервера")
