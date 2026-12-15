# PPASK-Coursework — веборієнтована SCADA «Система керування будівлею»

Курсова робота з дисципліни «Прикладне програмування автоматизованих систем керування», варіант 2.

## Склад рішення

| Проєкт | Призначення |
|---|---|
| `BuildingControl.Components` | бібліотека класів: датчики, механізми, регулятор з гістерезисом, перевірка меж, модель будівлі, MQTT-топіки та повідомлення |
| `BuildingControl` | консольний імітатор об'єкта: температура, вологість, CO₂, рух; опалення, вентиляція, освітлення; приймає команди й сценарії аварій |
| `BuildingControl.Web` | SCADA на ASP.NET Core MVC: мнемосхема, керування, межі аварій, історія, тренди, журнали, ролі, Telegram |
| `BuildingControl.Tests` | модульні тести xUnit (32 тести) |

## MQTT-топіки (JSON)

| Топік | Напрям | Вміст |
|---|---|---|
| `building/1/sensors/{temperature,humidity,co2,motion}` | симулятор → SCADA | `{ value, unit, measuredAtUtc }` |
| `building/1/actuators/{heating,ventilation,lighting}/state` | симулятор → SCADA (retained) | стан, режим, уставки, причина |
| `building/1/commands/actuators/{key}` | SCADA → симулятор | `auto`, `manual`, `on`, `off`, `setpoints` |
| `building/1/commands/scenario` | SCADA → симулятор | `Normal`, `Overheat`, `Cold`, `HighHumidity`, `HighCo2` |
| `building/1/events/command-ack` | симулятор → SCADA | підтвердження виконання команди |
| `building/1/simulator/status` | симулятор → SCADA (retained) | поточний сценарій |

## Ролі

* **Без ролі** (новий користувач після реєстрації, роль призначає адміністратор): перегляд мнемосхеми, історії, трендів і журналу аварій.
* **Operator**: усе вищезазначене, а також керування механізмами, уставки та збереження показань.
* **Technician**: усе, що доступно оператору, а також межі аварій, сценарії симуляції, сповіщення і журнал команд.
* **Admin**: усе, що доступно технічному спеціалісту, а також користувачі та журнал входів.

## Автоматичне керування

* Опалення: увімкнення при 19 °C і нижче, вимкнення при 22 °C.
* Вентиляція: увімкнення при вологості від 62 % або CO₂ від 1000 ppm; вимкнення при вологості до 50 %, якщо CO₂ знизився до 800 ppm.
* Освітлення: за датчиком руху.

## Запуск

Потрібні .NET 8 SDK, SQL Server LocalDB і Mosquitto на `127.0.0.1:1883`.

1. Скопіюйте `BuildingControl.Web/appsettings.Development.example.json` у `appsettings.Development.json` і задайте паролі.
2. Telegram (необов'язково):
   ```
   cd BuildingControl.Web
   dotnet user-secrets set "Telegram:BotToken" "<токен>"
   dotnet user-secrets set "Telegram:ChatId" "<chat id>"
   ```
3. Запустіть симулятор: `dotnet run --project BuildingControl`.
4. Запустіть вебзастосунок: `dotnet run --project BuildingControl.Web`. Міграції бази даних застосовуються автоматично.
5. Запустіть тести: `dotnet test`.

Секрети (паролі, токен бота) у репозиторій не потрапляють.
