package main

import (
	"context"
	"log"
	"sync"
	"time"
)

const capabilityTemperature = "temperature"

// Poller reads sensors that have an address and publishes their readings
type Poller struct {
	registry  *Registry
	adapter   *HTTPAdapter
	publisher *Publisher
}

func (p *Poller) Run(ctx context.Context, interval time.Duration) {
	ticker := time.NewTicker(interval)
	defer ticker.Stop()
	for {
		var wg sync.WaitGroup
		for _, device := range p.registry.Polled() {
			wg.Add(1)
			go func() {
				defer wg.Done()
				p.Poll(ctx, device)
			}()
		}
		wg.Wait()

		select {
		case <-ctx.Done():
			return
		case <-ticker.C:
		}
	}
}

func (p *Poller) Poll(ctx context.Context, device Device) {
	reading, _, err := p.adapter.Get(ctx, *device.Address)
	if err != nil {
		log.Printf("Failed to poll device %s: %v", device.ID, err)
		p.reportStatus(ctx, device, statusOffline)
		return
	}
	p.PublishReading(ctx, device, reading)
}

func (p *Poller) PublishReading(ctx context.Context, device Device, reading Reading) {
	err := p.publisher.Publish(ctx, topicTelemetry, typeTelemetryReceived, device.ID, TelemetryReceived{
		DeviceID:   device.ID,
		HomeID:     device.HomeID,
		Capability: capabilityTemperature,
		Value:      reading.Value,
		Unit:       reading.Unit,
		MeasuredAt: reading.Timestamp,
	})
	if err != nil {
		log.Printf("Failed to publish a reading of device %s: %v", device.ID, err)
		return
	}
	p.reportStatus(ctx, device, statusOnline)
}

// reportStatus publishes the status only when it has changed
func (p *Poller) reportStatus(ctx context.Context, device Device, status string) {
	if p.registry.Status(device.ID) == status {
		return
	}
	err := p.publisher.Publish(ctx, topicDeviceReports, typeStateReported, device.ID,
		StateReported{DeviceID: device.ID, Status: status, States: []State{}})
	if err != nil {
		log.Printf("Failed to publish the status of device %s: %v", device.ID, err)
		return
	}
	p.registry.SetStatus(device.ID, status)
}
