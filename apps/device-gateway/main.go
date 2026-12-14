package main

import (
	"context"
	"log"
	"net/http"
	"os"
	"os/signal"
	"sync"
	"syscall"
	"time"
)

func main() {
	ctx, stop := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	defer stop()

	port := getEnv("PORT", "8083")
	brokers := getEnv("KAFKA_BROKERS", "kafka:9092")
	devicesURL := getEnv("DEVICES_URL", "http://devices-service:8082")
	temperatureURL := getEnv("TEMPERATURE_API_URL", "http://temperature-api:8081")
	pollInterval, err := time.ParseDuration(getEnv("POLL_INTERVAL", "30s"))
	if err != nil || pollInterval <= 0 {
		log.Fatalf("Invalid POLL_INTERVAL: %s", os.Getenv("POLL_INTERVAL"))
	}

	registry := newRegistry()
	publisher := newPublisher(brokers)
	httpAdapter := newHTTPAdapter()
	poller := &Poller{registry: registry, adapter: httpAdapter, publisher: publisher}
	dispatcher := &Dispatcher{registry: registry, http: httpAdapter, simulated: SimulatedAdapter{}, publisher: publisher}
	legacyAPI := &LegacyAPI{temperatureURL: temperatureURL, registry: registry, adapter: httpAdapter, poller: poller}

	// The monolith needs the HTTP API even if Kafka or the devices service is not ready yet
	server := &http.Server{Addr: ":" + port, Handler: legacyAPI.Routes()}
	go func() {
		log.Printf("device-gateway is listening on port %s", port)
		if err := server.ListenAndServe(); err != http.ErrServerClosed {
			log.Fatal(err)
		}
	}()

	for ctx.Err() == nil {
		err := registry.Load(ctx, devicesURL)
		if err == nil {
			log.Printf("Device settings are loaded")
			break
		}
		log.Printf("Failed to load device settings, retrying: %v", err)
		sleep(ctx, retryDelay)
	}

	var wg sync.WaitGroup
	run := func(work func()) {
		wg.Add(1)
		go func() {
			defer wg.Done()
			work()
		}()
	}
	run(func() { consume(ctx, brokers, topicDeviceEvents, handleDeviceEvent(registry, poller)) })
	run(func() { consume(ctx, brokers, topicDeviceCommands, handleCommand(dispatcher)) })
	run(func() { poller.Run(ctx, pollInterval) })

	<-ctx.Done()
	shutdownCtx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
	defer cancel()
	server.Shutdown(shutdownCtx)
	wg.Wait()
	publisher.Close()
}

func getEnv(key, defaultValue string) string {
	if value := os.Getenv(key); value != "" {
		return value
	}
	return defaultValue
}
