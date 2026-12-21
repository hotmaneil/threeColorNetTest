#include <Arduino.h>
#include <HTTPClient.h>
#include <WiFi.h>

constexpr int RedPin = 25;
constexpr int YellowPin = 26;
constexpr int GreenPin = 27;
constexpr int Off = -1;
constexpr int LedPins[] = {RedPin, YellowPin, GreenPin};
constexpr char StateUrl[] = "http://host.wokwi.internal:5202/api/light/state";

int activePin = Off;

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
