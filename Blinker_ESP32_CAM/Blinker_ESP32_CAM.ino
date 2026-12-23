#define BLINKER_WIFI
#include <Blinker.h>
#include "ESP32_CAM_SERVER.h"
#include <WiFi.h>
#include <WiFiServer.h>

#define DEBUG_SERIAL 1

char auth[] = "你的Blinker密钥";
char ssid[] = "你的WiFi名称";
char pswd[] = "你的WiFi密码";

bool setup_camera = false;

// 新建组件对象
BlinkerButton Button2("btn-q");
BlinkerButton Button3("btn-h");
BlinkerButton Button4("btn-z");
BlinkerButton Button5("btn-y");

// TCP服务器相关变量
WiFiServer tcpServer(4210);  // TCP服务器监听端口4210
WiFiClient tcpClient;
bool tcp_initialized = false;
unsigned long tcpLastConnectTime = 0;
const unsigned long TCP_RECONNECT_INTERVAL = 5000; // 5秒重连间隔

unsigned long lastHeartbeatTime = 0;
const unsigned long HEARTBEAT_INTERVAL = 2000; // 每2秒发送一次心跳

//前面左右两个电机控制
const int F_L_IN1 = 12;
const int F_L_IN2 = 13;
const int F_R_IN3 = 15;
const int F_R_IN4 = 14;

// 电机运行状态 - 非阻塞控制
bool motor_running = false;
unsigned long motor_start_time = 0;
const unsigned long MOTOR_RUN_DURATION = 1000; // 电机运行时间1秒

// 电机控制指令定义
#define MOTOR_STOP 0    // 停止
#define MOTOR_FORWARD 1  // 前进
#define MOTOR_BACKWARD 2 // 后退
#define MOTOR_LEFT 3     // 左转
#define MOTOR_RIGHT 4    // 右转

// 封装电机控制函数 - 用数字控制方向
void control_motor(int direction) {
  // 先停止所有电机
  digitalWrite(F_L_IN1, LOW);
  digitalWrite(F_L_IN2, LOW);
  digitalWrite(F_R_IN3, LOW);
  digitalWrite(F_R_IN4, LOW);

  // 根据方向指令设置电机状态
  switch(direction) {
    case MOTOR_FORWARD:  // 前进
      digitalWrite(F_L_IN1, LOW);
      digitalWrite(F_L_IN2, HIGH);
      digitalWrite(F_R_IN3, LOW);
      digitalWrite(F_R_IN4, HIGH);
      break;

    case MOTOR_BACKWARD: // 后退
      digitalWrite(F_L_IN1, HIGH);
      digitalWrite(F_L_IN2, LOW);
      digitalWrite(F_R_IN3, HIGH);
      digitalWrite(F_R_IN4, LOW);
      break;

    case MOTOR_LEFT:     // 左转
      digitalWrite(F_L_IN1, LOW);
      digitalWrite(F_L_IN2, LOW);
      digitalWrite(F_R_IN3, LOW);
      digitalWrite(F_R_IN4, HIGH);
      break;

    case MOTOR_RIGHT:    // 右转
      digitalWrite(F_L_IN1, LOW);
      digitalWrite(F_L_IN2, HIGH);
      digitalWrite(F_R_IN3, LOW);
      digitalWrite(F_R_IN4, LOW);
      break;

    case MOTOR_STOP:     // 停止
      // 所有电机已经设为LOW,无需额外操作
      break;

    default:
      // 无效指令,保持停止状态
      break;
  }

  // 更新运行状态
  if(direction != MOTOR_STOP) {
    motor_running = true;
    motor_start_time = millis();
  } else {
    motor_running = false;
  }
}

// 【修改】停止所有电机，使用英文函数名，编译器合法
void stop_all_motors() {
  control_motor(MOTOR_STOP);
}

void setupTCP() {
  if (tcp_initialized) return;
  
  if (DEBUG_SERIAL) {
    Serial.println("==========================================");
    Serial.print("TCP服务器启动中... ");
    Serial.print("监听IP: ");
    Serial.print(WiFi.localIP());
    Serial.print(" 端口: ");
    Serial.println(4210);
  }
  
  tcpServer.begin(4210);
  tcpServer.setNoDelay(true);
  tcpServer.setTimeout(1);
  tcp_initialized = true;
  
  if (DEBUG_SERIAL) {
    Serial.println("TCP服务器启动成功!");
    Serial.println("==========================================");
  }
}

void handleTCPClient() {
  if (!tcpClient || !tcpClient.connected()) {
    tcpClient = tcpServer.available();
    if (tcpClient) {
      if (DEBUG_SERIAL) {
        Serial.println("==========================================");
        Serial.println("Unity客户端已连接!");
        Serial.print("客户端IP: ");
        Serial.println(tcpClient.remoteIP());
        Serial.println("==========================================");
      }
      tcpLastConnectTime = millis();
    } else {
      if (millis() - tcpLastConnectTime > TCP_RECONNECT_INTERVAL) {
        tcpLastConnectTime = millis();
        if (DEBUG_SERIAL) {
          Serial.println("无客户端连接，重启TCP服务器...");
        }
        tcpServer.stop();
        tcp_initialized = false;
        setupTCP();
      }
    }
  }

  if (tcpClient && tcpClient.connected()) {
    if (tcpClient.available()) {
      String command = tcpClient.readStringUntil('\n');
      command.trim();
      
      if (DEBUG_SERIAL) {
        Serial.print("收到Unity指令: ");
        Serial.println(command);
      }

      if (command.length() == 1) {
        char cmd = command.charAt(0);
        
        switch(cmd) {
          case 'F': case 'f':
            control_motor(MOTOR_FORWARD);
            if (DEBUG_SERIAL) Serial.println("执行: 前进");
            break;
          case 'B': case 'b':
            control_motor(MOTOR_BACKWARD);
            if (DEBUG_SERIAL) Serial.println("执行: 后退");
            break;
          case 'L': case 'l':
            control_motor(MOTOR_LEFT);
            if (DEBUG_SERIAL) Serial.println("执行: 左转");
            break;
          case 'R': case 'r':
            control_motor(MOTOR_RIGHT);
            if (DEBUG_SERIAL) Serial.println("执行: 右转");
            break;
          case 'S': case 's':
            stop_all_motors();
            if (DEBUG_SERIAL) Serial.println("执行: 停止");
            break;
          default:
            if (DEBUG_SERIAL) {
              Serial.print("未知指令: ");
              Serial.println(cmd);
            }
            break;
        }
      }
    }

    if (millis() - lastHeartbeatTime >= HEARTBEAT_INTERVAL) {
      String heartbeat = "ALIVE," + WiFi.localIP().toString();
      tcpClient.println(heartbeat);
      if (DEBUG_SERIAL) {
        Serial.println("发送心跳包: " + heartbeat);
      }
      lastHeartbeatTime = millis();
    }
  } else {
    if (tcpClient) {
      tcpClient.stop();
      if (DEBUG_SERIAL) {
        Serial.println("Unity客户端断开连接");
      }
    }
  }
}

//前进
void button2_callback(const String & state) {
  if(state=="tap" ){
    Button2.color("#000000");
    Button2.print("前进");
    control_motor(MOTOR_FORWARD);
  }
}

//后退
void button3_callback(const String & state) {
  if(state=="tap" ){
    Button3.color("#000000");
    Button3.print("后退");
    control_motor(MOTOR_BACKWARD);
  }
}

//左转
void button4_callback(const String & state) {
  if(state=="tap" ){
    Button4.color("#000000");
    Button4.print("左转");
    control_motor(MOTOR_LEFT);
  }
}

//右转
void button5_callback(const String & state) {
  if(state=="tap" ){
    Button5.color("#000000");
    Button5.print("右转");
    control_motor(MOTOR_RIGHT);
  }
}

void dataRead(const String & data) {
    BLINKER_LOG("Blinker readString: ", data);
    Blinker.vibrate();
    uint32_t BlinkerTime = millis();
    Blinker.print("millis", BlinkerTime);
}

void setup() {
  Serial.begin(115200);
  Serial.setDebugOutput(false);
  delay(500);
  
  if (DEBUG_SERIAL) {
    Serial.println();
    Serial.println("==========================================");
    Serial.println("ESP32 CAM 启动中...");
    Serial.println("==========================================");
  }
  
  BLINKER_DEBUG.stream(Serial);

  pinMode(F_L_IN1, OUTPUT);
  pinMode(F_L_IN2, OUTPUT);
  pinMode(F_R_IN3, OUTPUT);
  pinMode(F_R_IN4, OUTPUT);
  digitalWrite(F_L_IN1, LOW);
  digitalWrite(F_L_IN2, LOW);
  digitalWrite(F_R_IN3, LOW);
  digitalWrite(F_R_IN4, LOW);

  Blinker.begin(auth, ssid, pswd);
  Blinker.attachData(dataRead);
  Button2.attach(button2_callback);
  Button3.attach(button3_callback);
  Button4.attach(button4_callback);
  Button5.attach(button5_callback);
  
  if (DEBUG_SERIAL) {
    Serial.println("系统启动完成，等待WiFi连接...");
  }
}

void loop() {
  Blinker.run();

  if(motor_running && (millis() - motor_start_time >= MOTOR_RUN_DURATION)) {
    stop_all_motors();
  }

  if(WiFi.status() == WL_CONNECTED && !tcp_initialized) {
    setupTCP();
  }

  if(WiFi.status() == WL_CONNECTED && !setup_camera)
  {
    setupCamera();
    setup_camera = true;

    if (DEBUG_SERIAL) {
      Serial.println("==========================================");
      Serial.println("Video Stream Server Started!");
      Serial.print("   MJPEG Stream: http://");
      Serial.print(WiFi.localIP());
      Serial.println("/stream");
      Serial.println("==========================================");
    }
  }

  if(tcp_initialized) {
    handleTCPClient();
  } else {
    if (WiFi.status() == WL_CONNECTED && millis() - tcpLastConnectTime > TCP_RECONNECT_INTERVAL) {
      tcpLastConnectTime = millis();
      if (DEBUG_SERIAL) {
        Serial.println("TCP Server not started, trying to restart...");
      }
      setupTCP();
    }
  }
}