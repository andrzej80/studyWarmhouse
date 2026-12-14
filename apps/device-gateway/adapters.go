package main

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"io"
	"net/http"
	"time"
)

var errNotSupported = errors.New("the device does not support commands")

// Adapter sends commands to devices over their own protocol
type Adapter interface {
	Execute(ctx context.Context, device Device, command Command) error
}

// Reading is a response of the Temperature API
type Reading struct {
	Value     float64   `json:"value"`
	Unit      string    `json:"unit"`
	Timestamp time.Time `json:"timestamp"`
}

// HTTPAdapter polls the sensors that were installed before the new system
type HTTPAdapter struct {
	client *http.Client
}

func newHTTPAdapter() *HTTPAdapter {
	return &HTTPAdapter{client: &http.Client{
		Timeout: 5 * time.Second,
		// A redirect could lead to a host that is not allowed
		CheckRedirect: func(*http.Request, []*http.Request) error { return http.ErrUseLastResponse },
	}}
}

func (a *HTTPAdapter) Execute(context.Context, Device, Command) error {
	return errNotSupported
}

// Get returns the parsed reading together with the original response body
func (a *HTTPAdapter) Get(ctx context.Context, address string) (Reading, []byte, error) {
	request, err := http.NewRequestWithContext(ctx, http.MethodGet, address, nil)
	if err != nil {
		return Reading{}, nil, err
	}
	response, err := a.client.Do(request)
	if err != nil {
		return Reading{}, nil, err
	}
	defer response.Body.Close()
	if response.StatusCode != http.StatusOK {
		return Reading{}, nil, fmt.Errorf("unexpected status code: %d", response.StatusCode)
	}

	body, err := io.ReadAll(io.LimitReader(response.Body, 64*1024))
	if err != nil {
		return Reading{}, nil, err
	}
	var reading Reading
	if err := json.Unmarshal(body, &reading); err != nil {
		return Reading{}, nil, err
	}
	if reading.Timestamp.IsZero() {
		reading.Timestamp = time.Now().UTC()
	}
	return reading, body, nil
}

// SimulatedAdapter stands in for MQTT and partner devices: there is no real equipment in the MVP,
// so every command is executed successfully
type SimulatedAdapter struct{}

func (SimulatedAdapter) Execute(context.Context, Device, Command) error {
	return nil
}
