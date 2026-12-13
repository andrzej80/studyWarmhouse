package main

import (
	"encoding/json"
	"log"
	"math"
	"math/rand"
	"net/http"
	"os"
	"time"
)

const (
	minTemperature = 15.0
	maxTemperature = 30.0
)

// TemperatureResponse matches the format expected by the smart_home application
type TemperatureResponse struct {
	Value       float64   `json:"value"`
	Unit        string    `json:"unit"`
	Timestamp   time.Time `json:"timestamp"`
	Location    string    `json:"location"`
	Status      string    `json:"status"`
	SensorID    string    `json:"sensor_id"`
	SensorType  string    `json:"sensor_type"`
	Description string    `json:"description"`
}

func main() {
	port := os.Getenv("PORT")
	if port == "" {
		port = "8081"
	}

	log.Printf("temperature-api is listening on port %s", port)
	log.Fatal(http.ListenAndServe(":"+port, newRouter()))
}

func newRouter() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("GET /temperature", getByLocation)
	mux.HandleFunc("GET /temperature/{sensorID}", getBySensorID)
	return mux
}

// getByLocation handles GET /temperature?location=
func getByLocation(w http.ResponseWriter, r *http.Request) {
	query := r.URL.Query()
	writeTemperature(w, query.Get("location"), query.Get("sensorId"))
}

// getBySensorID handles GET /temperature/{sensorID}
func getBySensorID(w http.ResponseWriter, r *http.Request) {
	writeTemperature(w, "", r.PathValue("sensorID"))
}

func writeTemperature(w http.ResponseWriter, location, sensorID string) {
	location, sensorID = resolveSensor(location, sensorID)

	response := TemperatureResponse{
		Value:       randomTemperature(),
		Unit:        "°C",
		Timestamp:   time.Now().UTC(),
		Location:    location,
		Status:      "active",
		SensorID:    sensorID,
		SensorType:  "temperature",
		Description: "Temperature sensor in " + location,
	}

	w.Header().Set("Content-Type", "application/json; charset=utf-8")
	if err := json.NewEncoder(w).Encode(response); err != nil {
		log.Printf("Failed to write response: %v", err)
	}
}

// resolveSensor fills in the missing location or sensor ID
func resolveSensor(location, sensorID string) (string, string) {
	// If no location is provided, use a default based on sensor ID
	if location == "" {
		switch sensorID {
		case "1":
			location = "Living Room"
		case "2":
			location = "Bedroom"
		case "3":
			location = "Kitchen"
		default:
			location = "Unknown"
		}
	}

	// If no sensor ID is provided, generate one based on location
	if sensorID == "" {
		switch location {
		case "Living Room":
			sensorID = "1"
		case "Bedroom":
			sensorID = "2"
		case "Kitchen":
			sensorID = "3"
		default:
			sensorID = "0"
		}
	}

	return location, sensorID
}

// randomTemperature returns a random value rounded to two decimal places
func randomTemperature() float64 {
	value := minTemperature + rand.Float64()*(maxTemperature-minTemperature)
	return math.Round(value*100) / 100
}
