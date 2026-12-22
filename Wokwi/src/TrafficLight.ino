#include <Arduino.h>
#include <atomic>
#include <HTTPClient.h>
#include <cJSON.h>
#include <WiFi.h>

constexpr int RedPin = 25;
constexpr int YellowPin = 26;
constexpr int GreenPin = 27;
constexpr int Off = -1;
constexpr int LedPins[] = {RedPin, YellowPin, GreenPin};
constexpr char StateUrl[] = "http://host.wokwi.internal:5202/api/light/state";

int activePin = Off;
SemaphoreHandle_t stateLock;
std::atomic<unsigned> writeVersion{0};
void applyState(const String& state);
std::atomic<uint8_t> lightBits{0};

// Read one Modbus TCP request. Close on incomplete or malformed frames.
bool readRequest(WiFiClient& client) {
  uint8_t frame[260];
  if (client.readBytes(frame, 7) != 7 || frame[2] || frame[3]) return false;
  const unsigned length = (frame[4] << 8) | frame[5];
  if (length < 2 || length > 254 || frame[6] != 1) return false;
  if (client.readBytes(frame + 7, length - 1) != length - 1) return false;

  uint8_t error = 0;
  if (frame[7] == 15) {
    // FC15: write all three coils together, allowing at most one active LED.
    if (length != 8 || frame[12] != 1 || frame[10] || frame[11] != 3) error = 3;
    else if (frame[8] || frame[9]) error = 2;
    else {
      const uint8_t bits = frame[13];
      if (bits != 0 && bits != 1 && bits != 2 && bits != 4) error = 3;
      else {
        xSemaphoreTake(stateLock, portMAX_DELAY);
        ++writeVersion;
        applyState(bits == 1 ? "red" : bits == 2 ? "yellow" : bits == 4 ? "green" : "off");
        xSemaphoreGive(stateLock);
        frame[5] = 6; // Echo start address and coil count.
        return client.write(frame, 12) == 12;
      }
    }
  } else if (frame[7] != 1) {
    error = 1;
  } else if (length != 6) {
    error = 3;
  } else {
    const unsigned start = (frame[8] << 8) | frame[9];
    const unsigned count = (frame[10] << 8) | frame[11];
    if (!count || count > 2000) error = 3;
    else if (start + count > 3) error = 2;
    else {
      frame[8] = 1;
      frame[9] = (lightBits.load() >> start) & ((1u << count) - 1);
    }
  }
  if (error) {
    frame[7] |= 0x80;
    frame[8] = error;
  }
  frame[5] = error ? 3 : 4;
  const size_t size = 6 + frame[5];
  return client.write(frame, size) == size;
}

// Keep serving reads while the HTTP client waits for the API.
void serveModbus(void*) {
  WiFiServer server(502);
  for (;;) {
    while (WiFi.status() != WL_CONNECTED) delay(100);
    server.begin();
    while (WiFi.status() == WL_CONNECTED) {
      WiFiClient client = server.available();
      if (client) {
        unsigned long last = millis();
        while (client.connected() && millis() - last < 5000) {
          if (client.available()) {
            if (!readRequest(client)) break;
            last = millis();
          }
          delay(5);
        }
        client.stop();
      }
      delay(10);
    }
    server.end();
  }
}

void applyState(const String& state) {
  int nextPin = Off;
  if (state == "red") {
    nextPin = RedPin;
  } else if (state == "yellow") {
    nextPin = YellowPin;
  } else if (state == "green") {
    nextPin = GreenPin;
  } else if (state != "off") {
    Serial.println("Unexpected light state: " + state);
    return;
  }

  if (nextPin == activePin) {
    return;
  }

  if (activePin != Off) {
    digitalWrite(activePin, LOW);
  }
  if (nextPin != Off) {
    digitalWrite(nextPin, HIGH);
  }
  activePin = nextPin;
  lightBits.store(nextPin == RedPin ? 1 : nextPin == YellowPin ? 2 : nextPin == GreenPin ? 4 : 0);
  Serial.println("Light: " + state);
}

void setup() {
  Serial.begin(115200);
  for (int pin : LedPins) {
    pinMode(pin, OUTPUT);
    digitalWrite(pin, LOW);
  }

  Serial.println("Light: off");
  WiFi.mode(WIFI_STA);
  WiFi.setAutoReconnect(true);
  WiFi.begin("Wokwi-GUEST", "", 6);
  stateLock = xSemaphoreCreateMutex();
  xTaskCreate(serveModbus, "modbus", 4096, nullptr, 1, nullptr);
}

void loop() {
  if (WiFi.status() == WL_CONNECTED) {
    WiFiClient connection;
    HTTPClient http;
    http.setConnectTimeout(1500);
    http.setTimeout(1500);
    if (http.begin(connection, StateUrl)) {
      const unsigned version = writeVersion.load();
      const int status = http.GET();
      if (status == HTTP_CODE_OK) {
        const String body = http.getString();
        cJSON* response = cJSON_Parse(body.c_str());
        const cJSON* success = cJSON_GetObjectItemCaseSensitive(response, "sendSuccess");
        const cJSON* light = cJSON_GetObjectItemCaseSensitive(response, "currentLight");
        if (cJSON_IsTrue(success) && cJSON_IsString(light)) {
          xSemaphoreTake(stateLock, portMAX_DELAY);
          // Discard a poll started before a newer Modbus write.
          if (version == writeVersion.load()) applyState(light->valuestring);
          xSemaphoreGive(stateLock);
        } else {
          Serial.println("Invalid or unsuccessful light state response");
        }
        cJSON_Delete(response);
      } else {
        Serial.printf("Light API request failed: %d\n", status);
      }
      http.end();
    }
  }
  delay(500);
}
