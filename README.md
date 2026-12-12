# SteamVR No Headset

헤드셋 없이 SteamVR을 실행하도록 설정을 켜고 끄는 Windows용 도구입니다. 트래커만 써서 버튜버 방송이나 모션 캡처를 할 때 씁니다.

[username223/SteamVRNoHeadset](https://github.com/username223/SteamVRNoHeadset) 가이드가 설명하는 수동 편집을 버튼 하나로 대신합니다. 원본 가이드는 [아래](#원본-가이드-수동-방법)에 그대로 있습니다.

English summary is [below](#english).

## 받기

[릴리스 페이지](https://github.com/YuSa64/SteamVRNoHeadset/releases/latest)에서 `SteamVRNoHeadset.exe` 하나만 받으면 됩니다. 설치할 것은 없습니다.

처음 실행하면 "Windows의 PC 보호" 창이 뜹니다. 코드 서명이 없는 파일이라 그렇습니다. **추가 정보 → 실행**을 누르면 됩니다.

## 사용법

1. SteamVR이 켜져 있으면 끕니다.
2. `SteamVRNoHeadset.exe`를 실행합니다. 위쪽 점검 세 줄이 모두 ✔인지 확인합니다.
3. **헤드셋 없이 사용 켜기**를 누릅니다.
4. SteamVR을 실행합니다.

한 번 켜 두면 도구를 닫거나 PC를 다시 켜도, SteamVR이 업데이트되어도 유지됩니다.

실제 헤드셋을 다시 쓰려면 SteamVR을 끄고 **원래대로 되돌리기**를 누릅니다.

### 점검 목록

| 줄 | 실패했을 때 |
|---|---|
| SteamVR 설치됨 | Steam에서 SteamVR을 설치합니다. 다른 곳에 설치했다면 **변경…** 으로 SteamVR 폴더를 직접 고릅니다. |
| 널 드라이버 있음 | Steam에서 SteamVR의 파일 무결성 검사를 합니다. |
| 설정 폴더 찾음 | Steam을 한 번 실행한 뒤 도구를 다시 엽니다. |

### 백업

- 처음 켤 때 원래 설정 파일을 자동으로 한 번 백업합니다.
- 그 뒤로는 **지금 백업**을 누를 때만 백업이 생깁니다.
- 목록에서 날짜를 골라 **복원**을 누르면 그 시점으로 돌아갑니다. 그 뒤에 바뀐 SteamVR 설정은 모두 사라지니, 평소에는 **원래대로 되돌리기**를 쓰세요.
- 백업 파일은 설정 파일과 같은 폴더에 `steamvr.vrsettings.날짜-시각.bak` 이름으로 있습니다. **폴더 열기**로 볼 수 있습니다.

## 켜면 바뀌는 것

`<Steam>\config\steamvr.vrsettings` 파일에 아래 값을 넣습니다. 되돌리면 이 값들만 지웁니다.

| 구역 | 키 | 값 | 하는 일 |
|---|---|---|---|
| `driver_null` | `enable` | `true` | 가상 헤드셋 역할을 하는 널 드라이버를 켭니다 |
| `steamvr` | `requireHmd` | `false` | 헤드셋이 없어도 실행되게 합니다 |
| `steamvr` | `forcedDriver` | `"null"` | 널 드라이버를 헤드셋으로 씁니다 |
| `steamvr` | `activateMultipleDrivers` | `true` | 트래커 드라이버가 함께 켜지게 합니다 |
| `driver_null` | `windowWidth`, `windowHeight` | `1` | Headset Window를 1픽셀로 줄입니다 |
| `power` | `pauseCompositorOnStandby` | `false` | 헤드셋이 대기 상태일 때 VR이 일시 정지되지 않게 합니다 |

원본 가이드와 달리 SteamVR 폴더의 `default.vrsettings`는 건드리지 않습니다. 그 파일은 SteamVR이 업데이트될 때마다 덮어써지기 때문입니다.

## 알려진 한계

- **Headset Window는 없앨 수 없습니다.** 널 드라이버는 화면을 데스크톱 창으로 띄우게 되어 있고, 끄는 설정이 없습니다. 화면 밖으로 옮기는 것도 SteamVR이 받아 주지 않습니다. 그래서 1픽셀 점으로 줄여 둡니다. 작업 표시줄과 Alt+Tab에는 계속 보입니다.
- SteamVR이 실행 중일 때는 설정을 바꿀 수 없습니다. SteamVR이 종료하면서 설정 파일을 다시 쓰기 때문입니다.
- Windows 전용입니다.
- SteamVR 2.19.6과 2.19.7, Windows 11에서 확인했습니다.

## 직접 빌드

`build.cmd`를 실행합니다. Windows에 들어 있는 C# 컴파일러를 쓰므로 설치할 것이 없습니다.

```
build.cmd
SteamVRNoHeadset.exe --selftest
```

`--selftest`는 설정 병합, 백업, 경로 감지 로직을 임시 폴더에서 검증하고 결과를 종료 코드로 돌려줍니다(0이면 통과).

## English

A small Windows tool that switches SteamVR's "no headset" mode on and off, for using trackers without an HMD (VTubing, motion capture). It automates the manual edits described in [username223/SteamVRNoHeadset](https://github.com/username223/SteamVRNoHeadset).

- Download `SteamVRNoHeadset.exe` from the [releases page](https://github.com/YuSa64/SteamVRNoHeadset/releases/latest). Nothing to install. The file is unsigned, so Windows SmartScreen asks once: choose **More info → Run anyway**.
- Close SteamVR, run the tool, press the first button (enable), then start SteamVR. The second button reverts.
- It writes the values listed in the table above to `<Steam>\config\steamvr.vrsettings`, not to the `default.vrsettings` files, so they survive SteamVR updates. The original file is backed up once before the first change.
- The "Headset Window" of the null driver cannot be removed or moved off-screen; the tool shrinks it to 1×1 pixel.
- The interface is in Korean.

## 원본 가이드 (수동 방법)

아래는 [username223](https://github.com/username223)이 쓴 원본 README입니다.

### Running SteamVR without a headset attached (using the null driver)

You will need to edit two files, the `default.vrsettings` of the null driver, and the `default.vrsettings` of SteamVR.

#### Steam Directory

Both files are contained in your steam directory. Where that directory is depends on your operating system.

##### Windows

On Windows this is usually `C:\Program Files (x86)\Steam\`, unless you installed Steam on another drive.

##### Linux

On Linux it depends on whether you've installed steam from the homepage or from the official package manager.

If installed from the homepage, at least on Ubuntu, it should be in `~/.local/share/Steam`, while the official package manger places it in `~/.steam`.

#### Null Driver File

The null driver file can be found in `*Steam Directory*/steamapps/common/SteamVR/drivers/null/resources/settings/default.vrsettings`.

Open the null driver file and replace `"enable": false,` with `"enable": true,`.

#### SteamVR Config File

The second file, the SteamVR config file, can be found in `*Steam Directory*/steamapps/common/SteamVR/resources/settings/default.vrsettings`

Change `"requireHmd": true,` to `"requireHmd": false,`, `"forcedDriver": "",` to `"forcedDriver": "null",` and `        "activateMultipleDrivers": false,` to `"activateMultipleDrivers": true,`.

Notice that, like it says at the top of the file, this file will be replaced when SteamVR updates. If you want, you can place the settings in your `steamvr.vrsettings` file located somewhere in the Steam directory. Make sure you place them under the `steamvr` header.

## 라이선스

MIT. [LICENSE](LICENSE)를 보세요.
