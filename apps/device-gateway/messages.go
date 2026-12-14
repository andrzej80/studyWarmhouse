package main

import (
	"crypto/rand"
	"encoding/json"
	"fmt"
	"time"
)

const (
	topicDeviceCommands = "device-commands"
	topicDeviceReports  = "device-reports"
	topicDeviceEvents   = "device-events"
	topicTelemetry      = "telemetry"

	typeCommandRequested  = "device.command.requested"
	typeCommandCompleted  = "device.command.completed"
	typeCommandFailed     = "device.command.failed"
	typeStateReported     = "device.state.reported"
	typeDeviceRegistered  = "device.registered"
	typeDeviceUpdated     = "device.updated"
	typeDeviceRemoved     = "device.removed"
	typeTelemetryReceived = "telemetry.received"

	statusOnline  = "online"
	statusOffline = "offline"

	reasonExpired    = "expired"
	reasonNoResponse = "no_response"
	reasonRejected   = "rejected"
)

// Envelope is the common format of all Kafka messages
type Envelope struct {
	MessageID  string          `json:"messageId"`
	Type       string          `json:"type"`
	OccurredAt time.Time       `json:"occurredAt"`
	Data       json.RawMessage `json:"data"`
}

// Device contains the settings needed to work with a device
type Device struct {
	ID       string  `json:"deviceId"`
	HomeID   string  `json:"homeId"`
	Protocol string  `json:"protocol"`
	Address  *string `json:"address"`
	KeyHash  *string `json:"keyHash"`
}

type Command struct {
	ID         string    `json:"commandId"`
	DeviceID   string    `json:"deviceId"`
	Capability string    `json:"capability"`
	Value      string    `json:"value"`
	ExpiresAt  time.Time `json:"expiresAt"`
}

type CommandCompleted struct {
	CommandID string `json:"commandId"`
	DeviceID  string `json:"deviceId"`
}

type CommandFailed struct {
	CommandID string `json:"commandId"`
	DeviceID  string `json:"deviceId"`
	Reason    string `json:"reason"`
}

type State struct {
	Capability string `json:"capability"`
	Value      string `json:"value"`
}

type StateReported struct {
	DeviceID string  `json:"deviceId"`
	Status   string  `json:"status"`
	States   []State `json:"states"`
}

type TelemetryReceived struct {
	DeviceID   string    `json:"deviceId"`
	HomeID     string    `json:"homeId"`
	Capability string    `json:"capability"`
	Value      float64   `json:"value"`
	Unit       string    `json:"unit"`
	MeasuredAt time.Time `json:"measuredAt"`
}

func newEnvelope(messageType string, data any) ([]byte, error) {
	body, err := json.Marshal(data)
	if err != nil {
		return nil, err
	}
	return json.Marshal(Envelope{
		MessageID:  newUUID(),
		Type:       messageType,
		OccurredAt: time.Now().UTC(),
		Data:       body,
	})
}

// newUUID returns a random UUID (version 4)
func newUUID() string {
	var b [16]byte
	rand.Read(b[:])
	b[6] = b[6]&0x0f | 0x40
	b[8] = b[8]&0x3f | 0x80
	return fmt.Sprintf("%x-%x-%x-%x-%x", b[0:4], b[4:6], b[6:8], b[8:10], b[10:])
}
