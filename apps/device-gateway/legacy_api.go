package main

import (
	"context"
	"log"
	"net/http"
	"net/url"
	"time"
)

// LegacyAPI has the same endpoints as the Temperature API. The monolith calls it instead of the sensors,
// so the readings that it shows are also published to Kafka. It is removed together with the monolith
type LegacyAPI struct {
	temperatureURL string
	registry       *Registry
	adapter        *HTTPAdapter
	poller         *Poller
}

func (a *LegacyAPI) Routes() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("GET /health", func(w http.ResponseWriter, _ *http.Request) {
		w.Header().Set("Content-Type", "application/json")
		w.Write([]byte(`{"status":"ok"}`))
	})
	mux.HandleFunc("GET /temperature", func(w http.ResponseWriter, r *http.Request) {
		a.forward(w, r, a.temperatureURL+"/temperature?"+r.URL.Query().Encode())
	})
	mux.HandleFunc("GET /temperature/{sensorID}", func(w http.ResponseWriter, r *http.Request) {
		a.forward(w, r, a.temperatureURL+"/temperature/"+url.PathEscape(r.PathValue("sensorID")))
	})
	return mux
}

func (a *LegacyAPI) forward(w http.ResponseWriter, r *http.Request, address string) {
	reading, body, err := a.adapter.Get(r.Context(), address)
	if err != nil {
		log.Printf("Failed to get %s: %v", address, err)
		http.Error(w, `{"error":"sensor is not available"}`, http.StatusBadGateway)
		return
	}

	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	w.Write(body)

	// The monolith does not wait for Kafka
	if device, ok := a.registry.FindByAddress(address); ok {
		go func() {
			ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
			defer cancel()
			a.poller.PublishReading(ctx, device, reading)
		}()
	}
}
