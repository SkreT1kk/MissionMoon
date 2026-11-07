# Зарядная станция

Готовый prefab: `Assets/MissionMoon/Prefabs/Stations/ChargingStation.prefab`.
Исходник: `ArtSource/Blender/ChargingStation.blend`. Генератор: `ArtSource/Blender/BuildChargingStation.py` (Blender 5.2).

Мультяшный корпус с двумя открытыми гнёздами. Габариты в Unity примерно 1,59 × 1,67 × 0,87 м; pivot на полу, вертикальная ось Y, лицевая сторона -Z. Помещается на площадку 1,8 × 1,8 м. 36 MeshRenderer, 9 материалов URP/Lit, около 30 тыс. треугольников. Текстуры не требуются.

`BatteryDock_A` / `BatteryDock_B` — точки для bottom-centre pivot существующих `MM_DrillBattery_Empty/Charged`. Оба гнезда проверены с аккумуляторами исходного масштаба; коллайдеры корпуса не перекрывают их. `BatteryApproach_A/B` — точки перед гнёздами. `PowerInput` — силовой разъём; `InteractionPoint` — точка взаимодействия.

`DisplayGlass` — отдельная поверхность. `ScreenCenter`, `ScreenRight`, `ScreenTop` задают центр и полуширину/полувысоту экрана (примерно 0,812 × 0,268 м). Для будущего интерфейса отключить `ScreenDemo` с декоративной надписью и пиктограммами, затем добавить Canvas. `ServiceHatch` — отдельная задняя крышка.

Сейчас это только модель и физический prefab. В магазине, игровой зарядке и UI логике она пока не участвует. Рабочая сцена не изменялась. Студийный пол, камеры и свет есть только в .blend и не входят в FBX.

Надписи LUNA / ENERGY, CHARGE и буквы гнёзд удалены из Blender-исходника. Экранный макет оставлен. Справа установлен общий разъём `MM_PowerSocket` вместо декоративной кабельной петли; `SocketConnect` задаёт реальную точку подключения.
