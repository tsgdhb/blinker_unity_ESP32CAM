# blinker_unity_ESP32CAM

ESP32-CAM 拍摄画面，Unity 电脑端实时显示，Blinker 手机端远程控制的三端联动项目。

## 目录说明

| 文件夹 | 内容 | 怎么打开 |
| --- | --- | --- |
| `Blinker_ESP32_CAM/` | ESP32-CAM 固件 | Arduino IDE |
| `UnityApp/` | Unity 电脑端工程 | Unity Hub 添加该目录 |
| `blinker/` | Blinker 手机端界面配置 | Blinker App 导入 |

## 使用方法

1. 用 Arduino IDE 打开 `Blinker_ESP32_CAM/Blinker_ESP32_CAM.ino`，填入自己的 WiFi 名称、密码和 Blinker 密钥，烧录到 ESP32-CAM
2. 用 Unity Hub 添加 `UnityApp/` 目录，打开场景，把视频流地址改成 ESP32 的 IP，点击运行
3. 在 Blinker App 中导入 `blinker/blinker-ui-config.txt`，填入同一个密钥

## 硬件

- ESP32-CAM（AI Thinker）
- 安装了 Blinker 的手机
- 运行 Unity 的电脑
