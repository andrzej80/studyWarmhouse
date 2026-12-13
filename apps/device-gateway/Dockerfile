# Build stage
FROM golang:1.26-alpine AS builder

WORKDIR /app

COPY go.mod go.sum ./
RUN go mod download

COPY *.go ./
RUN CGO_ENABLED=0 GOOS=linux go build -o device-gateway

# Runtime stage
FROM alpine:latest

WORKDIR /app

COPY --from=builder /app/device-gateway .

EXPOSE 8083

CMD ["./device-gateway"]
