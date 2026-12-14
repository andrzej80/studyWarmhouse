package main

import (
	"context"
	"encoding/json"
	"log"
	"time"

	"github.com/segmentio/kafka-go"
)

const (
	consumerGroup = "device-gateway"
	retryDelay    = 2 * time.Second
)

type messageHandler func(ctx context.Context, message Envelope) error

// consume reads a topic until ctx is cancelled. A message is committed only after it is handled
func consume(ctx context.Context, brokers, topic string, handle messageHandler) {
	reader := kafka.NewReader(kafka.ReaderConfig{
		Brokers:     []string{brokers},
		GroupID:     consumerGroup + "-" + topic,
		Topic:       topic,
		StartOffset: kafka.FirstOffset,
		MaxWait:     500 * time.Millisecond,
	})
	defer reader.Close()

	for ctx.Err() == nil {
		message, err := reader.FetchMessage(ctx)
		if err != nil {
			if ctx.Err() == nil {
				log.Printf("Failed to read topic %s: %v", topic, err)
				sleep(ctx, retryDelay)
			}
			continue
		}

		var envelope Envelope
		if err := json.Unmarshal(message.Value, &envelope); err != nil {
			log.Printf("Skipped an invalid message in topic %s: %v", topic, err)
		} else {
			for ctx.Err() == nil {
				if err := handle(ctx, envelope); err == nil {
					break
				} else {
					log.Printf("Failed to handle %s, retrying: %v", envelope.Type, err)
					sleep(ctx, retryDelay)
				}
			}
		}

		if ctx.Err() == nil {
			if err := reader.CommitMessages(ctx, message); err != nil {
				log.Printf("Failed to commit topic %s: %v", topic, err)
			}
		}
	}
}

// handleDeviceEvent keeps device settings up to date
func handleDeviceEvent(registry *Registry, poller *Poller) messageHandler {
	return func(ctx context.Context, message Envelope) error {
		switch message.Type {
		case typeDeviceRegistered, typeDeviceUpdated:
			var device Device
			if err := json.Unmarshal(message.Data, &device); err != nil {
				log.Printf("Skipped an invalid %s: %v", message.Type, err)
				return nil
			}
			registry.Save(device)
			log.Printf("Device %s is saved", device.ID)
			if device.Address != nil {
				go poller.Poll(ctx, device)
			}
		case typeDeviceRemoved:
			var device Device
			if err := json.Unmarshal(message.Data, &device); err != nil {
				log.Printf("Skipped an invalid %s: %v", message.Type, err)
				return nil
			}
			registry.Remove(device.ID)
			log.Printf("Device %s is removed", device.ID)
		}
		return nil
	}
}

func handleCommand(dispatcher *Dispatcher) messageHandler {
	return func(ctx context.Context, message Envelope) error {
		if message.Type != typeCommandRequested {
			return nil
		}
		var command Command
		if err := json.Unmarshal(message.Data, &command); err != nil {
			log.Printf("Skipped an invalid command: %v", err)
			return nil
		}
		return dispatcher.Dispatch(ctx, command)
	}
}

func sleep(ctx context.Context, duration time.Duration) {
	select {
	case <-ctx.Done():
	case <-time.After(duration):
	}
}
