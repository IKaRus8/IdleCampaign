---
name: project-engineering
description: Работа с требованиями, кодом, инструкциями, ревью и приёмкой IdleCampaign. Применяй при подготовке и проверке изменений в этом репозитории.
---

# Инженерная работа в IdleCampaign

Прочти [AGENTS.md](../../../AGENTS.md), [маршруты](../../../.codex/agent-system/WORKFLOW.md) и своё поручение. Все команды выполняй в корне нужного checkout. Профили открывают этот файл явно, в том числе при отсутствии автоматического обнаружения навыков.

## Карта проекта

`README.md` описывает мобильную idle-игру, где отряд проходит бесконечный коридор и сражается с врагами. Для новых требований используй задание пользователя и принятые спецификации. Отдельного GDD при установке нет. Ниже фактические связи в рабочей копии. Перед правкой сверь их с текущей веткой, сценами и кодом.

| Область | Штатный путь и владелец |
| --- | --- |
| Старт | `Assets/Scenes/Boot.unity` → `StartSceneController.Start` → `ISceneLoadService.LoadMenuScene` → ключ `StartMenuScene`. В `Assets/Resources/ProjectContext.prefab` подключён `ProjectInstaller`, который связывает сервисы загрузки и создаёт `AddressablesManager`. |
| Меню | `Assets/Scripts/UI/UIDocuments/BootUIDocument.uxml` и `UI/UIStyle/TabbedMenu.uss`. В `StartMenuScene` обработчик `MainMenuController` по нажатию `PlayButton` вызывает `LoadLevelScene`. Сервис в `UI/Services/SceneLoadService.cs` запрашивает `RoadScene` через Addressables. Вкладками управляет `TabbedMenuController`. |
| Сцена игры | `DI/Installers/RoadSceneMainInstaller.cs` собирает зависимости сцены через Zenject. `InitGameSceneController` ждёт инициализации `SceneLoader` через UniTask. Ключ `DogPBR` даёт объект игрока, его принимает `SquadUnitsProvider`. |
| Дорога и враги | `GameLogic/Controllers/RoadController.cs` отслеживает контакт с игроком. `SegmentContainer` переносит сегмент, перестраивает NavMesh и обновляет `EdgeSegmentPos`. Подписчик UniRx `EnemyManager` вызывает `EnemySpawner` и при успешном броске `EnemyFactory`. Фабрика проверяет NavMesh для `DogPolyart`. Список групп принадлежит `EnemySquadsProvider`. |
| Бой | `PlayerSquadController` и `EnemySquadsController` в FixedUpdate вызывают `SquadUnitsStateManager` и `SquadEnemyStateManager`. Состояния в `GameLogic/State` и `GameLogic/StateEnemy`, радиусы в `GameInfoModels/UnitOptions.cs` и `EnemyOptions.cs`. Здоровье и смерть принадлежат `Models/Unit.cs` и `Models/Enemy.cs`. |

Короткие пути к C# и UI даны от `Assets/Scripts`. Проверь границы сборок по `.asmdef`, включая ссылки через GUID, и срок жизни привязок Zenject. Сверяй ключи с `Assets/AddressableAssetsData/AssetGroups`, версии пакетов с `Packages/manifest.json` и `packages-lock.json`. Сохраняй GUID. Создавай и переноси ассеты вместе с их `.meta` средствами Unity. Не включай постороннюю пересериализацию, Library, Temp, Logs и локальные настройки в доставку.

## Подготовка и версия

```powershell
git rev-parse --show-toplevel
git status --porcelain=v2 --branch --untracked-files=all
git remote
git diff --check
git diff --cached --check
```

Для изменений без коммита укажи базу, перечень проверенных файлов и, когда требуется точное сравнение, их SHA-256 через `Get-FileHash -LiteralPath <файл>`. Сверь новые файлы отдельно от вывода diff. Изменения Git выполняет оркестратор.

## Проверка агентской системы

Нужен Python 3.11+ со стандартной библиотекой. Используй терминал PowerShell из корня репозитория.

```powershell
python --version
python -B tools/validate_agent_system.py
python -B -m unittest discover -s tools -p test_agent_system.py -v
```

Сразу после каждой команды проверь `$LASTEXITCODE`. Ожидается 0, успешная проверка структуры, полный набор тестов без пропусков и итог `OK`. Сверь имена случаев с методами в `tools/test_agent_system.py`, в том числе негативные пробы профилей, навыка, маршрутов и обязательных разделов. Для поведенческой проверки выбери [сценарий](../../../.codex/agent-system/scenarios.md) и зафиксируй режим проверки. Результаты относятся только к агентской системе.

## Проверка продукта

Сначала выполни чтение из корня в PowerShell. Версия в рабочей копии определяет редактор для текущих файлов.

```powershell
Get-Content -LiteralPath ProjectSettings/ProjectVersion.txt
git show HEAD:ProjectSettings/ProjectVersion.txt
git status --short -- Assets/Scripts Packages ProjectSettings
git grep -n -E 'NUnit.Framework|\[(UnityTest|Test|TestCase)' -- 'Assets/Scripts/*.cs'
```

При установке рабочая копия использовала Unity 6000.7.1f1, а база — 2022.2.20f1. Не откатывай миграцию и не запускай автоматическое обновление по аналогии с другой веткой. В `Assets/Scripts` при установке игровых NUnit-тестов не найдено. Код 1 у поиска без совпадений означает пустую выборку. Тестовые примеры Zenject в `Assets/Plugins` не покрывают поведение игры.

Для изменения игры проверь компиляцию и затронутые сборки. Проведи релевантные EditMode и PlayMode тесты при их наличии. Для нового поведения добавь проверку по принятому решению. У Unity один владелец на checkout. При открытом Editor согласуй проверку в нём, не удаляй файл блокировки. Для свободной копии пример запуска через PowerShell 7 приведён ниже. Перед запуском задай `$env:UNITY_EDITOR` путём к подходящему Unity.exe и `$filter` именем существующего теста из Test Runner. Для PlayMode замени значение `$platform`.

```powershell
$platform = 'EditMode'
if (!$filter -or !$env:UNITY_EDITOR) { throw 'Укажи редактор и тест' }
$out = New-Item -ItemType Directory -Path (Join-Path $env:TEMP ([guid]::NewGuid().ToString()))
$xml = Join-Path $out.FullName "$platform.xml"
$log = Join-Path $out.FullName "$platform.log"
& $env:UNITY_EDITOR -batchmode -projectPath $PWD.Path -runTests -testPlatform $platform -testFilter $filter -testResults $xml -logFile $log | Out-Host
if ($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath $xml)) { throw "Проверь $log" }
([xml](Get-Content -LiteralPath $xml -Raw)).SelectNodes('//test-case') | Select-Object fullname,result
```

Сопоставь XML с ожидаемыми полными именами, количеством и результатом каждого случая. Пустой отчёт или пропуск не закрывает проверку. Учитывай ошибки компиляции и исключения в журнале. Приложи пути к свежим XML и логу. Используй отдельные тестовые данные, не трогай пользовательские сохранения.

Для проверки игрового пути открой в Editor `Assets/Scenes/Boot.unity` и войди в Play Mode. В `ProjectSettings/EditorBuildSettings.asset` на момент установки список сцен пуст, поэтому проверку в Editor и запуск сборки учитывай отдельно.

1. Дождись меню. Проверь переключение Home → Squad → Home и единственную видимую панель. Нажми Play штатным вводом.
2. Дождись загрузки RoadScene, появления игрока и скрытия панели загрузки. Проверь движение, смену сегментов и отсутствие ошибок Addressables и NavMesh.
3. Для правок боя проверь появление противника, сближение, атаку, урон, смерть и продолжение движения. Зафиксируй фактическую встречу. Пропуск случайного появления сам по себе не подтверждает неисправность.
4. Зафиксируй версию, среду, действительные результаты и ограничения. Для UI приложи сопоставимые кадры. По завершении проверь diff и сообщи о любых побочных изменениях.
