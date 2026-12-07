# No More Dying in the Dungeon

Динамичный фэнтези-экшен от первого лица от команды **HorseInCoat** для **Dungeon Game Jam 2026**. Сражайтесь с помощью магии четырёх стихий, пробегайте по стенам и набирайте стиль. Когда здоровье падает до нуля, судьбу мага решает бросок d20.

Ваш отряд отправился остановить ритуал, который должен был впустить злого бога в мир. Герои сами стали жертвами ритуала, и только вы, маг отряда, чудом выжили. Проберитесь через подземелье и предупредите мир о том, что случилось.

## Запуск

### Готовая сборка для Windows

1. Скачайте архив игры со страницы на itch.io и распакуйте его целиком в отдельную папку.
2. Откройте папку и запустите `NoMoreDyingInTheDungeon.exe` или одноимённый игре `.exe`, если имя файла в архиве отличается. Оставьте папку `*_Data` и сопутствующие файлы рядом с исполняемым файлом.
3. Начните игру из главного меню. Для онлайн-таблицы лидеров понадобится подключение к интернету.

### Запуск проекта в Unity

1. Установите **Unity 6.3 (6000.3.16f1)** через Unity Hub. Для загрузки зависимостей из Git установите Git и убедитесь, что он доступен в `PATH`.
2. Добавьте корневую папку репозитория в Unity Hub и откройте проект. Дождитесь загрузки пакетов и импорта ассетов.
3. Откройте [MainMenu.unity](Assets/Scenes/MainMenu.unity) и нажмите **Play**. Кнопка старта ведёт в сцену [Tutorial.unity](Assets/Scenes/Tutorial.unity).
4. Для создания Windows-сборки выберите Windows в **File → Build Profiles**, проверьте, что `MainMenu` стоит первой в списке сцен, и нажмите **Build**.

## Управление

| Действие | Клавиатура и мышь | Геймпад (обозначения Xbox) |
| --- | --- | --- |
| Движение | WASD или стрелки | Левый стик |
| Обзор и прицеливание | Мышь | Правый стик |
| Прыжок | Пробел | A |
| Подкат | Левый Ctrl или C | B |
| Выбор стихии | 1–4 или колесо мыши | |
| Базовая атака | ЛКМ | X |
| Особое заклинание | ПКМ | RB |
| Пауза | Esc | Start / Menu |

Для выбора стихии при игре с геймпадом используйте клавиатуру или мышь. Удержание **R** вызывает ручной откат к контрольной точке.

## Магия и движение

Базовые атаки не тратят ману. Особые заклинания расходуют её ячейки и восстанавливаются после применения. Некоторые снаряды могут отскочить от стены и скорректировать траекторию в сторону врага.

| Клавиша и стихия | Базовая атака (ЛКМ) | Особое заклинание (ПКМ) |
| --- | --- | --- |
| **1 · Fireball — огонь** | Огненный снаряд | Большой взрыв. Выстрел под ноги подбрасывает мага вверх. |
| **2 · Wind Gale — ветер** | Залп из нескольких снарядов с разбросом | Рывок в направлении взгляда с уроном врагам на пути. |
| **3 · Rock Bottom — камень** | Каменный снаряд, от которого могут перенаправляться подходящие выстрелы | Превращение в камень и резкое падение с уроном по области при приземлении. |
| **4 · Thunderport — молния** | Электрический снаряд | Телепортация к выбранному врагу и мощный добивающий удар. |

Подкат помогает сохранять скорость, а на спусках можно разогнаться. Подходите к стене под углом на скорости, чтобы пробежать по ней, и прыгайте от стены, чтобы сменить направление. Связывайте прыжки, отскоки и магические рывки, чтобы пересекать пропасти и атаковать с воздуха.

## Стиль, спасброски и результат

- **Стиль.** Убийства в воздухе, атаки с рикошетом и комбинации движений повышают ранг. Всего семь озвученных рангов: Dull, Cunning, Bold, Arcane, Spectacular, Spellbound и Sung by Bards.
- **Спасбросок.** При нулевом здоровье игра бросает d20. Заработанное стилем вдохновение даёт бонус, а высший ранг позволяет бросить два кубика и взять лучший результат.
- **Контрольные точки.** Успешный спасбросок повышает сложность следующего до новой контрольной точки. Провал добавляет череп. Три черепа приводят к перезапуску забега.
- **Итог.** Очки зависят от времени прохождения и среднего ранга стиля за забег. Личные рекорды хранятся локально, а результаты можно сравнить с другими игроками в онлайн-таблице.

## Техническая часть

Проект написан на **C#**. Рендеринг работает на **URP 17.3.0**, ввод — через **Unity Input System 1.20.1**. Для интерфейса используются UI Toolkit и uGUI, для навигации — Unity AI Navigation. Онлайн-таблица использует Unity Gaming Services Authentication и Leaderboards. Пакеты описаны в [Packages/manifest.json](Packages/manifest.json), а разрешённые версии зафиксированы в [Packages/packages-lock.json](Packages/packages-lock.json).

| Папка | Содержимое |
| --- | --- |
| [Assets/Scenes](Assets/Scenes) | Главное меню, уровень с обучением и тестовые сцены. |
| [Assets/Main/Scripts](Assets/Main/Scripts) | Движение, заклинания, бой, противники, стиль и подсчёт результата. |
| [Assets/Main/Scripts/Rollback](Assets/Main/Scripts/Rollback) | Контрольные точки, восстановление состояния секций и спасброски. |
| [Assets/Main/UI](Assets/Main/UI) | Интерфейс меню и игровых экранов. |
| [Assets/Main](Assets/Main), [Assets/Resources](Assets/Resources) | Модели, окружение, звук, эффекты и префабы, включая префаб игрока. |

Через `PlayerPrefs` сохраняются настройки громкости, имя игрока, доступная для продолжения сцена и личные рекорды. Состояние текущей секции для отката ведёт отдельная система контрольных точек.

## Авторы и лицензии

### HorseInCoat

| Участник | Вклад |
| --- | --- |
| **Illios_jul** | Геймдизайн, звук, дизайн уровней |
| **Kinuar_Kun** | Геймдизайн, тестирование, дизайн уровней |
| **Rindik** | Программирование |
| **Sealdude** | 3D- и 2D-графика |

За исключением перечисленных ниже материалов, контент игры создан командой HorseInCoat. Лицензия на оригинальные материалы команды в репозитории пока не указана.

### Сторонние материалы

| Материал | Автор и источник | Лицензия или уведомление |
| --- | --- | --- |
| Модель и текстуры d20, инструменты для граней | Adam Myhre, [Unity-Baldurs-Gate-Dice-Roller](Assets/DiceRoller/README.md) | [The Unlicense](Assets/DiceRoller/LICENSE.txt) |
| UnifrakturCook | j. 'mach' wust, Peter Wiegel | [SIL Open Font License 1.1](Assets/Main/Fonts/UnifrakturCook/OFL.txt) |
| Courier Prime | The Courier Prime Project Authors | [SIL Open Font License 1.1](Assets/Main/Fonts/Courier_Prime/OFL.txt) |
| Chokokutai | The Chokokutai Project Authors | [SIL Open Font License 1.1](Assets/Main/Fonts/Chokokutai/OFL.txt) |
| Liberation Sans | Red Hat, Inc. | [SIL Open Font License 1.1](Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt) |
| Steam Audio | Valve Corporation | [Apache License 2.0, уведомление в исходниках](Assets/Plugins/SteamAudio/Scripts/Runtime/Context.cs) |
| DOTween / DOTween Pro | Daniele Giardini (Demigiant) | [Уведомление и условия Demigiant](Assets/Plugins/Demigiant/DOTween/readme.txt) |
| Open Sans | Дизайн — Steve Matteson. © 2020 [The Open Sans Project Authors](https://github.com/googlefonts/opensans) | [SIL Open Font License 1.1](https://openfontlicense.org/open-font-license-official-text/) |
| NaughtyAttributes | © 2017 Denis Rizov, [репозиторий пакета](https://github.com/dbrizov/NaughtyAttributes) | [MIT License](https://github.com/dbrizov/NaughtyAttributes/blob/master/LICENSE) |
| Trails VFX — URP | Vefects, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/trails-vfx-urp-242574) | Standard Unity Asset Store EULA |
| Zap VFX | Vefects, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/particles/spells/zap-vfx-303478) | Standard Unity Asset Store EULA |
| Real Spells Demo | u3d, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/particles/spells/real-spells-demo-10-free-spell-vfx-with-light-and-sound-429574) | Standard Unity Asset Store EULA |
| Flexible Cel Shader | Zachary Petersen, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/shaders/flexible-cel-shader-built-in-pipeline-112979) | Standard Unity Asset Store EULA |
| Height Fog | SKGames, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/shaders/height-fog-118960) | Standard Unity Asset Store EULA |
| Trajectory Predictor | Bolt-Scripts, [Unity Asset Store](https://assetstore.unity.com/packages/tools/physics/trajectory-predictor-55752) | Standard Unity Asset Store EULA |
| Free Quick Effects Vol. 1 | Gabriel Aguiar Prod, [Unity Asset Store](https://assetstore.unity.com/packages/vfx/particles/free-quick-effects-vol-1-304424) | Standard Unity Asset Store EULA |
| Smooth Camera Shaker | FirstGearGames, [Unity Asset Store](https://assetstore.unity.com/packages/tools/camera/smooth-camera-shaker-162991) | Standard Unity Asset Store EULA |
| Odin Inspector и Odin Validator | Sirenix, получены через Unity Asset Store | Условия лицензии приобретённых продуктов |
| More Effective Coroutines (MEC) | Digital Dust, [Unity Asset Store](https://assetstore.unity.com/packages/slug/54975) | Условия импортированной версии |
| Музыка | Создана на бесплатном тарифе Suno (Basic) | Только для законного личного некоммерческого использования по [условиям Suno](https://suno.com/terms). |

### Неиспользованные эффекты

По данным команды, **OutlineFilter** и **PixelationFx** не использовались в игре. Их GitHub-версии по-прежнему указаны в [манифесте проекта](Packages/manifest.json), а в [настройках URP](Assets/Settings/PC_Renderer.asset) остались ссылки на оба эффекта. Состав опубликованной сборки отдельно не проверялся. NullTale указывает для GitHub-версий ограничение на некоммерческое использование.

- **OutlineFilter** — [репозиторий GitHub](https://github.com/NullTale/OutlineFilter), [официальный релиз в Unity Asset Store](https://assetstore.unity.com/packages/vfx/shaders/fullscreen-camera-effects/270019).
- **PixelationFx** — [репозиторий GitHub](https://github.com/NullTale/PixelationFx), [официальный релиз в Unity Asset Store](https://assetstore.unity.com/packages/vfx/shaders/fullscreen-camera-effects/271730).

#### Лицензия GitHub-версий NullTale

Copyright (c) 2023 NullTale  
License for Non-Commercial Use with Author Attribution

- For commercial use, consider purchasing a license from the Asset Store, or contact the author.
- This product cannot be used in any commercial projects or activities with monetization purposes.
- You may not sell, publish, or distribute the source code or any modifications of this product as your own.
- The source code cannot be used to create other tools, be ported to other engines, or included in any commercial product.
- Attribution ("Copyright (c) 2023 NullTale") must be retained in the final version of the product, including in executable or distributed forms.
- You are free to use this product in non-commercial jam games, studies, and applications.
- You may tweak or modify the product for personal use, without the right to distribute.
- Any violation of the terms of this license may result in legal consequences.

The software is provided "as is," without warranty of any kind, express or implied.  
The author disclaims any responsibility for illegal use and is not liable for any consequences arising from such use.

- [Электронная почта](mailto:nulltale@gmail.com)
- [X](https://x.com/nulltale)
- [Discord](https://discord.gg/CkdQvtA5un)
