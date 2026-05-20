# Teleportation2

Unturned RocketMod plugin — ระบบ TPA (Teleport Ask) พร้อม cooldown, delay, whitelist/blacklist, combat/raid mode และ effects

## Features

- **TPA flow** — `/tpa <player>` ส่งคำขอ teleport, `/tpa accept|deny|cancel`
- **Cooldown** — กำหนด cooldown ต่อผู้เล่น พร้อมรองรับ VIP permission tier
- **Delay** — หน่วงเวลาก่อน teleport พร้อม countdown ใน chat, ยกเลิกถ้า sender/target ขยับเกิน distance ที่ตั้ง
- **Whitelist / Blacklist** — auto-accept สำหรับ group/admin/whitelist, block จาก blacklist
- **Combat / Raid mode** — block TPA escape/support ระหว่างต่อสู้/raid, block command ระหว่าง mode
- **Storage** — JSON (default) หรือ MySQL/MariaDB
- **Effects** — visual effects ตอนรับ/ส่ง/accept/teleport

## Installation

1. วาง `Teleportation2.dll` + `plugin.xml` ที่ `Servers/<server>/Rocket/Plugins/Teleportation2/`
2. ถ้าใช้ MySQL — วาง `MySql.Data.dll` ที่ `Servers/<server>/Rocket/Libraries/`
3. Start server หนึ่งครั้งเพื่อ generate config
4. แก้ `Teleportation2.configuration.xml` ตามต้องการ
5. Restart server

## Configuration

### Database

```xml
<Database>
  <Provider>json</Provider>  <!-- หรือ "mysql" -->
  <MySQLConnectionString>Server=localhost;Database=unturned;Uid=root;Password=xxx</MySQLConnectionString>
  <BlacklistTableName>TPABlacklists</BlacklistTableName>
  <WhitelistTableName>TPAWhitelists</WhitelistTableName>
  <AutoAcceptDisabledTableName>TPAAutoAcceptDisabled</AutoAcceptDisabledTableName>
</Database>
```

### MySQL/MariaDB Compatibility

Plugin ใช้ **MySql.Data 6.6.5** (net40 build) เพราะ Unturned ใช้ Mono runtime ที่ไม่รองรับ MySql.Data / MySqlConnector รุ่นใหม่ (จะติด dependency อย่าง `System.Threading.Tasks.Extensions`, `System.Management`)

ถ้าจะ build เอง อย่าอัปเกรด MySql.Data เกิน 6.8.x

### General Rules

```xml
<GeneralRules>
  <UseUnsafeTeleport>false</UseUnsafeTeleport>
  <BlockFromVehicles>false</BlockFromVehicles>
  <BlockToVehicles>false</BlockToVehicles>
  <CancelOnSenderMove>true</CancelOnSenderMove>
  <CancelOnTargetMove>false</CancelOnTargetMove>
  <MaxMoveDistance>3</MaxMoveDistance>
  <RequestExpiryTime>30</RequestExpiryTime>
  <EnableSeparatePermissions>false</EnableSeparatePermissions>
</GeneralRules>
```

ถ้า `EnableSeparatePermissions=true` ผู้เล่นต้องมี permission `tpa.send` และ target ต้องมี `tpa.accept`

### Cooldown & Delay (VIP)

```xml
<VIPCooldowns>
  <VIPCooldown Permission="teleportation2.vip" Cooldown="30" />
  <VIPCooldown Permission="teleportation2.mvp" Cooldown="20" />
</VIPCooldowns>
```

ระบบจะเลือกค่าต่ำสุดที่ผู้เล่นมีสิทธิ์

## Commands

| Command | Description |
|---------|-------------|
| `/tpa <player>` | ส่ง TPA request |
| `/tpa accept [player]` | รับ request (ระบุ sender ได้ถ้ามีหลายคำขอ) |
| `/tpa deny [player]` | ปฏิเสธ |
| `/tpa cancel [player]` | ยกเลิก request ที่ส่งไป |

## Permissions

| Permission | Description |
|------------|-------------|
| `tpa` | ใช้ command พื้นฐาน |
| `tpa.send` | ส่ง request (เมื่อ `EnableSeparatePermissions=true`) |
| `tpa.accept` | รับ request (เมื่อ `EnableSeparatePermissions=true`) |
| `tpa.groupaccept` | auto-accept จากสมาชิก group |
| `teleportation2.vip` / `teleportation2.mvp` | ลด cooldown/delay ตาม config |

## Building from source

ต้องใช้ `csc.exe` จาก **.NET Framework 4** (ไม่ใช่ Roslyn ของ VS รุ่นใหม่ เพราะ IL จะไม่ compatible กับ Mono ของ Unturned)

```powershell
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /target:library /out:bin\Release\Teleportation2.dll /nologo `
  /r:"libs\Assembly-CSharp.dll" /r:"libs\com.rlabrecque.steamworks.net.dll" `
  /r:"libs\MySql.Data.dll" /r:"libs\netstandard.dll" `
  /r:"libs\Rocket.API.dll" /r:"libs\Rocket.Core.dll" /r:"libs\Rocket.Unturned.dll" `
  /r:"libs\SDG.NetTransport.dll" /r:"libs\UnityEngine.CoreModule.dll" `
  /r:"libs\UnityEngine.dll" /r:"libs\UnturnedDat.dll" `
  Commands.cs Configuration.cs Main.cs MySqlStorage.cs Storage.cs Translations.cs
```

## Author

MARU
