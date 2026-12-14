package main

import (
	"context"
	"errors"
	"log"
	"time"
)

const (
	commandTimeout = 5 * time.Second
	// A command can arrive a little earlier than the device settings, they are in different topics
	deviceWaitTime = 3 * time.Second
)

// Dispatcher chooses an adapter, sends the command to the device and publishes the result
type Dispatcher struct {
	registry  *Registry
	http      Adapter
	simulated Adapter
	publisher *Publisher
}

func (d *Dispatcher) Dispatch(ctx context.Context, command Command) error {
	if !time.Now().Before(command.ExpiresAt) {
		return d.fail(ctx, command, reasonExpired)
	}

	device, ok := d.waitForDevice(ctx, command.DeviceID)
	if !ok {
		return d.fail(ctx, command, reasonRejected)
	}

	executeCtx, cancel := context.WithTimeout(ctx, commandTimeout)
	defer cancel()
	if err := d.adapterFor(device).Execute(executeCtx, device, command); err != nil {
		log.Printf("Command %s failed: %v", command.ID, err)
		if errors.Is(err, errNotSupported) {
			return d.fail(ctx, command, reasonRejected)
		}
		return d.fail(ctx, command, reasonNoResponse)
	}

	log.Printf("Command %s is executed: device %s, %s = %s", command.ID, command.DeviceID, command.Capability, command.Value)
	err := d.publisher.Publish(ctx, topicDeviceReports, typeStateReported, device.ID, StateReported{
		DeviceID: device.ID,
		Status:   statusOnline,
		States:   []State{{Capability: command.Capability, Value: command.Value}},
	})
	if err != nil {
		return err
	}
	return d.publisher.Publish(ctx, topicDeviceReports, typeCommandCompleted, device.ID,
		CommandCompleted{CommandID: command.ID, DeviceID: command.DeviceID})
}

func (d *Dispatcher) adapterFor(device Device) Adapter {
	if device.Address != nil {
		return d.http
	}
	return d.simulated
}

func (d *Dispatcher) waitForDevice(ctx context.Context, id string) (Device, bool) {
	deadline := time.Now().Add(deviceWaitTime)
	for {
		device, ok := d.registry.Find(id)
		if ok || ctx.Err() != nil || time.Now().After(deadline) {
			return device, ok
		}
		time.Sleep(200 * time.Millisecond)
	}
}

func (d *Dispatcher) fail(ctx context.Context, command Command, reason string) error {
	return d.publisher.Publish(ctx, topicDeviceReports, typeCommandFailed, command.DeviceID,
		CommandFailed{CommandID: command.ID, DeviceID: command.DeviceID, Reason: reason})
}
