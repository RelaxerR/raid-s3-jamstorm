# Подключение HUD к graybox-сцене

[Структура HUD](gameplay-hud.md) · [Управление graybox](graybox-controls.md) · [Оглавление](index.md)

## Ассеты и ссылки

Сцена: `Assets/_Project/Scenes/Graybox/SecondCatchGraybox.unity`.
Префаб: `Assets/_Project/Prefabs/UI/GameplayHud.prefab`.

В `Presentation` записан экземпляр префаба. Сценовые overrides назначают корневому `GameplayHud`:

- `_boat` → `Boat/BoatController`;
- `_player` → `Boat/Player/PlayerController`;
- `_mapCenter` → `Environment/HomeIsland/IslandCenter`.

Префаб не хранит внешних ссылок на сцену. Он содержит Canvas, CanvasScaler, все представления и внутренние ссылки на UI. Его можно перенести в другую сцену и назначить эти три источника в Inspector или вызвать `Bind`. Префаб уже сохранён как самостоятельный ассет, все вложенные объекты готовы к дальнейшему редактированию через Prefab Mode.

```text
Presentation
  GameplayHud                       Canvas, CanvasScaler, GameplayHud
    HarpoonCrosshair                прицел у станции гарпуна
    SafeArea                        внутренние 90% экрана
      BoatStatusPanel                 BoatStatusPanel, Image
        StatusText                    Text
        HitPointsTrack                Image
          HitPointsFill               Image
          HullHealthIcon              Image
      ControlModeView                 ControlModeView, Image
        ModeText                      Text
        StationIcon                   Image
      InteractionHintView             InteractionHintView, Image
        HintText                      Text
      CompassView                     CompassView, Image
        CompassDial                   Image, циферблат
        WindDirection                 Image, направление ветра относительно носа
        HeadingText                   Text
        FutureDirectionMarkers        выключен
      MinimapView                     MinimapView, Image
        Caption                       Text
        SeaArea                       Image
          IslandPlaceholder           Image, подпись центра
          NorthLabel                  Text
          FutureMapMarkers
            FishMarkers               выключен
            RockMarkers               выключен
            PortMarkers               выключен
            SpiritMarkers             выключен
          BoatMarker                  Text, стрелка
        PlaceholderLabel              Text
      FutureGameplayIndicators        FutureGameplayIndicators
        CargoIndicator                включается в HomeShallows при наличии сессии
          CargoIcon, CargoFill        значок и шкала заполнения
        WoodIndicator                 включается в HomeShallows при наличии сессии
        TensionPlaceholder            натяжение троса при вываживании гарпуном
        ReelingPlaceholder            длина лески и прогресс вываживания
        LowHitPointsWarning           выключен, Image + дочерний Label
        FishReceivedNotification      выключен, Image + дочерний Label
        SpiritAppearedNotification    выключен, Image + дочерний Label
      RepairPrompt                   BoatRepairView, RepairIcon, Label, ProgressTrack → ProgressFill
```

В сцене `BoatController` явно получает `Wind`, `HelmStation` и `SailStation`. `WindController._boat` указывает на `Boat`, `_islandCenter` на `Environment/HomeIsland/IslandCenter`, `_seaSurface` на BoxCollider `Environment/Sea/SeaSurface/MapBoundary`. Руль ссылается на `RudderPivot`, под которым размещена балка `RudderBeam`, вытянутая вдоль носа. Парус хранит три положения и угол в собственной станции, визуал остаётся в `SailCloth`.

Начальные HP равны 100/100, парус сложен, угол 0°, скорость 0. Обычный ветер направлен по +Z, скорость 3, сила 1. Для выбора следующего типа и направления ветер использует случайный интервал 120–300 с. Переход занимает 6 с. Между этими переходами при обычном ветре и шторме отдельный таймер каждые 4–7 с выбирает новую скорость в диапазоне текущего типа. Скорость плавно меняется за 1,5 с. Вероятность направления к острову растёт с расстоянием от него. Внешний радиус зоны ветра равен 200 м, границу моря задаёт BoxCollider объекта `MapBoundary`. Полная [модель ветра и движения](boat-wind-movement.md) содержит формулы и настройки.

Статусная панель префаба расширена до 560 × 310, текст до 528 × 262, панель режима перенесена на Y −346. Панель показывает тип ветра и его цвет, направление, скорость/силу, три положения паруса, эффективность вперёд, знаковую скорость, источник тяги и угол руля. Подсказки описывают удержание W/S для передней/обратной гребли и ступени паруса.

`SafeArea` использует отступы 5% через якоря. Это фиксированная безопасная область HUD.

## Ожидаемое поведение при ручном запуске

Начальный режим — «Ходьба», парус опущен, скорость 0, HP 100/100. Подсказка E появляется только у доступной станции. У руля показываются режим «Руль», A/D, W/S и выход; у паруса — режим «Парус», W/S, A/D и выход. Вход на станцию не включает греблю и не переключает парус. Выход E/Esc возвращает подсказки ходьбы, снимает команды гребли и руля, запускает плавное затухание тяги и рыскания, возврат балки в центр и выбег паруса с сохранением положения и итогового угла. Статус показывает тип/цвет/направление ветра, три положения паруса, угол, эффективность вперёд, направление гребли и угол руля. Панель статуса увеличена, режим управления расположен ниже неё. Движение обновляет скорость и положение стрелки карты, поворот — курс и ориентацию стрелки. Будущие индикаторы остаются невидимыми.

При отключении лодки статус сообщает о недоступности, компас убирает курс, карта скрывает маркер и подсказки управления заменяются сообщением. При отключении только игрока данные лодки остаются доступны, управление недоступно.

Автоматические проверки перечислены в [валидации](v2/validation.md). Визуальная оценка поведения и читаемости на 16:9 выполняется вручную.

Отдельные ограничения: [локальный HP и респавн](hud-boat-status.md), [схематичная карта](hud-minimap.md), [выключенные механики среза](hud-future-indicators.md).

## Подключение ремонта в HomeShallows

В экземпляре `GameplayHud` назначьте `_voyage` на `HomeShallowsController`, а `_repairCamera` — на компонент `Camera` объекта `Main Camera` в той же сцене. `_repairView` ссылается на `SafeArea/RepairPrompt` внутри префаба. В `LateUpdate` представление проецирует `BoatRepairController.PromptPosition` через эту камеру и скрывает подсказку за пределами кадра. В автономном graybox ссылки на рейс и камеру ремонта пустые, подсказка скрыта.

В `BoatRepairController` привяжите `_repairVisual` к `Player/Body/RepairVisual`. Временный наклон и движение этого меша начинаются со шкалой и сбрасываются при завершении и отмене. Коллайдер остаётся на `Body`, позиция игрока и ввод станций управляются прежними компонентами. [Параметры зон и сценарий проверки](v2/entities/boat.md#повреждения-и-ремонт)

## Подключение волн и HP

В существующую лодку добавлены `BoatHealth`, `BoatRespawnController`, `BoatBuoyancy` и кинематический Rigidbody. `BoatController._waves` и `BoatBuoyancy._waves` указывают на `SeaSurface/WaveController`, тот использует `HomeIsland/IslandCenter` и `OceanSystem` того же объекта моря. В Inspector плавучести явно назначены четыре дочерние точки корпуса. В порту создан `BoatRespawnPoint`, контроллер возврата ссылается на него и существующего игрока.

`GameplayHud` продолжает использовать прежние ссылки лодки и игрока. `BoatStatusPanel` показывает повреждение рядом с HP, меняет цвет полосы и выводит состояние возврата в строке движения. Дополнительно виден полный горизонтальный ход с дрейфом. При респавне подсказки и режим управления получают состояние недоступности игрока. Подробная [механика волн, контактов и возврата](boat-waves-buoyancy.md) содержит значения Inspector.

## Флаг, масса и орбитальная камера

`Boat/WindFlag` содержит `WindFlagController`, `_wind` → существующий WindController, `_flagVisual` → собственный Transform флага. `FlagCloth` направлен вдоль локальной +Z. Флаг остаётся дочерним лодке по положению, но каждый LateUpdate получает мировую ориентацию по ветру, компенсируя крен и поворот корпуса. Ось, смещение угла, порог, скорость и сглаживание доступны в Inspector.

В BoatController явно записаны масса 1000, эталонная масса 1000, инерция поворота 1.5, времена разгона/торможения 4/24 с, поворота 1.8/2.5 с, сопротивление 0.06/с и боковое 2.5/с. В станциях сохранены параметры инерции угла, гребли и диапазонов: [таблицы движения](boat-wind-movement.md).

`Presentation/Main Camera` остаётся вне лодки. `BoatCameraController._boat` → Boat, `_player` → PlayerController. Стандартная орбита 0° относительно кормы, высота обзора 42°, дистанция 7.4, границы дистанции 3…15 и угла 12…80°. ПКМ + мышь — обзор, колесо — приближение, V — плавный возврат. Поворот корпуса учитывается только по горизонтальному курсу. Общий `_stationOffset` складывается с `StationInteraction._cameraOffset`: у руля (0,0,−0.4), у паруса (0,0.2,0.4). Выход плавно возвращает обычный фокус без сброса ручной орбиты. Полный [контракт камеры](graybox-controls.md#камера).

Размер нижней панели подсказок — 1000 × 120, текстового поля — 950 × 98, размер шрифта — 22. Она содержит контекст станции и общую строку камеры. Статусная панель показывает остаточную гребную тягу и после выхода со станции. Геометрия воды использует [радиальную фазу четырёх компонентов](boat-waves-buoyancy.md#единая-поверхность-oceanpro), CPU и шейдер получают одинаковые центр, радиусы, амплитуды и время. В рейсе из Boot игрок опускает сеть у косяка, поднимает улов на палубу и складывает рыбу в бочки для продажи в порту. [Груз](v2/entities/cargo.md) · [Порт](v2/entities/port.md)

## Исправленная цепочка движения и крепление флага

В ассете SecondCatchGraybox сохранено крепление Boat/WindFlag на локальной высоте 2.025 у вершины SailMast вместо ошибочной 3.2. FlagCloth опущен на 0.15 относительно крепления. Родитель Boat, ссылки `_wind` и `_flagVisual` сохранены. WindFlagController меняет только мировой yaw: локальная позиция не записывается, масштаб и высота не меняются от ветра. Некорректное направление не сбрасывает последнюю корректную ориентацию. Вращение и качка лодки переносят крепление как обычного ребёнка; мировая ориентация компенсируется отдельно.

BoatController по-прежнему ссылается на HelmStation, SailStation, WindController и WaveController той же сцены. Масса/эталон остаются 1000/1000, пределы тяги и времена инерции сохраняются. `_waveDriftResponse = 1` задаёт темп приближения самостоятельного дрейфа лодки к скорости волн. Исправлен перенос продольного дрейфа в состояние тяги после расчёта разгона. Теперь состояния мировых скоростей независимы, Velocity — их сумма.

Порядок: ввод игрока → Update станций (50) → ход, yaw, волны, одно перемещение BoatController (100) → высота/наклон BoatBuoyancy (110) → LateUpdate представлений. Кинематический Rigidbody без гравитации не является вторым владельцем скорости; AddForce и отдельный физический ход не добавлены. Нормальное изменение OceanSystem не вызывает ResetMotion. Сброс предусмотрен для респавна/отключения. [Обоснование и ограничения диагностики](boat-wind-movement.md#исправление-регрессии-движения), [ручные сценарии](graybox-controls.md#ручные-сценарии-после-исправления).

## Центр и граница увеличенной карты

Сохранены GUID сцены и prefab, fileID существующих объектов и стартовые Transform. Структура сцены включает `Environment/HomeIsland/IslandCenter`, `Environment/HomePort`, `Environment/Sea/SeaSurface/MapBoundary`. WaveController, WindController и привязка `_mapCenter` экземпляра GameplayHud используют IslandCenter. Существующий BoxCollider с fileID 799446956 перенесён на MapBoundary, ссылка WindController._seaSurface сохранена. Его размер 400 × 2 × 400 доступен в Inspector. OceanSystem.oceanSize равен 400, радиусы волн и ветра равны 200. В prefab HUD `_worldSize` равен (400, 400).

WindFlag сохраняет родителя Boat, высоту, смещение и ссылки. FlagCloth имеет единичный local rotation и вытянут по +Z, Local Direction Axis задан (0, 0, 1). Для других моделей контроллер учитывает полную ось и корректирующий yaw.

[Мир](v2/entities/world.md) · [Автоматическая проверка сцены](v2/validation.md)
