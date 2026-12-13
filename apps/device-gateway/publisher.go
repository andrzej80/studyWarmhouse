package main

import (
	"context"
	"time"

	"github.com/segmentio/kafka-go"
)

// Publisher sends readings, states and command results to Kafka
type Publisher struct {
	writer *kafka.Writer
}

func newPublisher(brokers string) *Publisher {
	return &Publisher{writer: &kafka.Writer{
		Addr:         kafka.TCP(brokers),
		Balancer:     &kafka.Hash{},
		RequiredAcks: kafka.RequireAll,
		BatchTimeout: 10 * time.Millisecond,
	}}
}

// Publish uses the device ID as the key, so messages of one device stay in order
func (p *Publisher) Publish(ctx context.Context, topic, messageType, deviceID string, data any) error {
	body, err := newEnvelope(messageType, data)
	if err != nil {
		return err
	}
	return p.writer.WriteMessages(ctx, kafka.Message{Topic: topic, Key: []byte(deviceID), Value: body})
}

func (p *Publisher) Close() error {
	return p.writer.Close()
}
