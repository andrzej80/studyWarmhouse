package main

import (
	"context"
	"encoding/json"
	"fmt"
	"net/http"
	"sync"
	"time"
)

// Registry keeps device settings in memory
type Registry struct {
	mu       sync.RWMutex
	devices  map[string]Device
	statuses map[string]string
}

func newRegistry() *Registry {
	return &Registry{devices: map[string]Device{}, statuses: map[string]string{}}
}

// Load gets the settings of all devices from the devices service
func (r *Registry) Load(ctx context.Context, devicesURL string) error {
	ctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()

	request, err := http.NewRequestWithContext(ctx, http.MethodGet, devicesURL+"/internal/devices", nil)
	if err != nil {
		return err
	}
	response, err := http.DefaultClient.Do(request)
	if err != nil {
		return err
	}
	defer response.Body.Close()
	if response.StatusCode != http.StatusOK {
		return fmt.Errorf("unexpected status code: %d", response.StatusCode)
	}

	var devices []Device
	if err := json.NewDecoder(response.Body).Decode(&devices); err != nil {
		return err
	}
	for _, device := range devices {
		r.Save(device)
	}
	return nil
}

func (r *Registry) Save(device Device) {
	r.mu.Lock()
	defer r.mu.Unlock()
	r.devices[device.ID] = device
}

func (r *Registry) Remove(id string) {
	r.mu.Lock()
	defer r.mu.Unlock()
	delete(r.devices, id)
	delete(r.statuses, id)
}

func (r *Registry) Find(id string) (Device, bool) {
	r.mu.RLock()
	defer r.mu.RUnlock()
	device, ok := r.devices[id]
	return device, ok
}

func (r *Registry) FindByAddress(address string) (Device, bool) {
	r.mu.RLock()
	defer r.mu.RUnlock()
	for _, device := range r.devices {
		if device.Address != nil && *device.Address == address {
			return device, true
		}
	}
	return Device{}, false
}

// Polled returns the devices that the gateway has to poll
func (r *Registry) Polled() []Device {
	r.mu.RLock()
	defer r.mu.RUnlock()
	var devices []Device
	for _, device := range r.devices {
		if device.Address != nil {
			devices = append(devices, device)
		}
	}
	return devices
}

func (r *Registry) Status(id string) string {
	r.mu.RLock()
	defer r.mu.RUnlock()
	return r.statuses[id]
}

func (r *Registry) SetStatus(id, status string) {
	r.mu.Lock()
	defer r.mu.Unlock()
	if _, ok := r.devices[id]; ok {
		r.statuses[id] = status
	}
}
