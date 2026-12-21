#include <Arduino.h>
#include <atomic>
#include <HTTPClient.h>
#include <WiFi.h>

constexpr int RedPin = 25;
constexpr int YellowPin = 26;
constexpr int GreenPin = 27;
constexpr int Off = -1;
constexpr int LedPins[] = {RedPin, YellowPin, GreenPin};
constexpr char StateUrl[] = "http://host.wokwi.internal:5202/api/light/state";

int activePin = Off;
std::atomic<uint8_t> lightBits{0};

// Read one Modbus TCP request. Close on incomplete or malformed frames.
bool readRequest(WiFiClient& client) {
  uint8_t frame[260];
  if (client.readBytes(frame, 7) != 7 || frame[2] || frame[3]) return false;
  const unsigned length = (frame[4] << 8) | frame[5];
  if (length < 2 || length > 254 || frame[6] != 1) return false;
  if (client.readBytes(frame + 7, length - 1) != length - 1) return false;

  uint8_t error = 0;
  if (frame[7] != 1) {
    error = 1;  // Only FC01 is supported.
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
  xTaskCreate(serveModbus, "modbus", 4096, nullptr, 1, nullptr);
}

void loop() {
  if (WiFi.status() == WL_CONNECTED) {
    WiFiClient connection;
    HTTPClient http;
    http.setConnectTimeout(1500);
    http.setTimeout(1500);
    if (http.begin(connection, StateUrl)) {
      const int status = http.GET();
      if (status == HTTP_CODE_OK) {
        applyState(http.getString());
      } else {
        Serial.printf("Light API request failed: %d\n", status);
      }
      http.end();
    }
  }
  delay(500);
}
