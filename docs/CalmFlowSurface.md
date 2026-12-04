# Calm Flow Surface

Материал: `Assets/Main/Environment/FlowSurface/CalmFlow_Plane.mat`.
Шейдер: `Game/Environment/Calm Flow Surface`, Unity 6 / URP.
Назначен на `Plane (1)` в `SampleScene`, позиция и Scale сохранены.
Исходные Canyon/frozen материалы не изменены. Состояние сцены до назначения:
`Temp/RedFogBackup/SampleScene.before-flow-surface.unity`.

## Настройка в Inspector

- **Deep Color / Mist Color / Wave Highlight Color**: основа, дым, блики волн.
- **Emission**: усиление яркости для Bloom; сам шейдер не освещает другие объекты.
- **World Tile Size X Z**: размер полного тайла в метрах. Сейчас 64 × 64 м.
  Меньшее значение даёт более мелкий рисунок. Scale плейна не растягивает дым.
- **Mapping = World XZ**: непрерывный узор между соседними горизонтальными плейнами.
  При перемещении объекта рисунок остаётся привязан к миру.
- **Mapping = Mesh UV**: узор движется вместе с объектом. **Mesh UV Tiling** задаёт
  число повторов по UV; для стыков нескольких полных UV-плиток используйте целые числа.
  На горизонтальном Unity Plane UV и world XZ имеют разную ориентацию.
- **Pattern Offset**: смещение рисунка в тайлах.
- **Flow Direction / Speed**: направление и скорость течения; в World XZ скорость
  выражена в метрах/с. В Mesh UV это эквивалентная скорость по размеру World Tile Size.
- **Second Layer Speed / Swirl Strength / Smoke Evolution Speed**: встречный слой,
  завихрения и изменение формы облаков.
- **Mist Density / Contrast**: количество и выраженность дыма.
- **Water And Wave Blend / Wave Highlight Strength**: видимость спокойных волн.
- **World Wave Length**: длина волны в метрах. В Mesh UV вместо неё используется
  **Mesh UV Waves Per Tile**, округлённое до целого для непрерывного повтора.
- **Wave Speed**: частота движения волн в циклах/с.
- **Overall / Base / Mist Opacity**: общая прозрачность, плотная основа и дым.
  Для прозрачного дыма выставьте Base Opacity = 0. Для закрытого нижнего слоя = 1.
- **Soft Intersections / Intersection Fade**: плавный стык с непрозрачной геометрией.
  Нужна Depth Texture; у камер сцены она включена. Прозрачные поверхности, не
  пишущие глубину, этим способом не смягчаются.
- **Mesh UV Edge Fade**: мягкий край отдельного плейна. Для стыков плиток оставьте 0.
- **Detail Fade Start / End**: убирают мелкий рисунок вдали, уменьшая рябь.
- **Animation Speed**: общий множитель скорости, 0 замораживает анимацию.
- **Manual Time**: -1 использует время Unity; любое неотрицательное значение
  позволяет вручную просматривать анимацию в Editor.

Более дымный вариант: Water And Wave Blend = 0, Swirl Strength = 0.8,
Mist Contrast = 0.8. Более водный: Water And Wave Blend = 0.8,
Wave Highlight Strength = 0.45, Swirl Strength = 0.25.

## GPU Instancing и стоимость

Enable GPU Instancing включён на материале. В шейдере есть INSTANCING_ON,
передача instance ID в vertex/fragment и instanced `_InstanceData`:
XY = смещение тайла, Z = фаза времени в секундах, W = множитель плотности.
По умолчанию (0, 0, 0, 1). При программной настройке разных экземпляров передавайте
его через MaterialPropertyBlock, не создавая копии sharedMaterial.

Для совместного instanced draw нужны одинаковые mesh и shared material. Один
плейн уже является одним draw; выигрыш от instancing появляется на нескольких
экземплярах. Прозрачная сортировка и SRP Batcher могут менять фактическую
группировку MeshRenderer; смотрите Frame Debugger, не только галочку материала.
Шейдер проверен настоящим CommandBuffer.DrawMeshInstanced с двумя экземплярами.

Анимация не требует MonoBehaviour/Update или текстурного атласа. Это процедурный
pixel-эффект с двумя слоями шума и волнами; геометрия плейна не деформируется,
реальных отражений/рефракции и объёмного дыма нет. Прозрачные плейны всё равно
создают overdraw, поэтому не накладывайте много полноэкранных копий.

## Проверка

В изолированной preview scene выполнены сравнения 256 × 256 пикселей:

- World XZ: Scale 8 и 16 — средняя разница 0.0001 из 255.
- Анимация на 0 и 12 секунде — средняя разница 7.311 из 255.
- Mesh UV: полный плейн и две соседние половины — разница 0.0006 из 255.
- Instancing: INSTANCING_ON прогрет, DrawMeshInstanced(2) дал видимый результат.
- Новый shader компилируется без ошибок; новых ошибок Console после проверок нет.

Это функциональные проверки рендера, не замер FPS и не проверка мобильного GPU.
