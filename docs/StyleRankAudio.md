# Озвучка рангов стиля

Общая настройка: `Assets/Main/Audio/StyleRanks/StyleRankAudio.asset`.

**Volume Decibels** управляет всеми семью репликами. Начальное значение -6 dB;
0 dB — исходная громкость, -80 dB — выключено. Изменения применяются и во время
проигрывания. Дополнительно действуют Voices и Master существующего микшера.

Клипы Dull, Cunning, Bold, Arcane, Spectacular, Spellbound и Sung by Bards
находятся в `Assets/Main/Audio/StyleRanks/Clips`. Исходные WAV в Music/Fl/Jam
не изменены.

**Announce Rank Drops** включает озвучку понижений, включая возврат к Dull.
Новая реплика прерывает предыдущую. При скачке через несколько рангов звучит
только итоговый ранг. Повтор без изменения ранга ничего не запускает.

В `Assets/Resources/Prefabs/Player.prefab` создан дочерний объект
`Style Rank Voice`: один 2D AudioSource и StyleRankAnnouncer. PlayerSounds
передаёт ему RankChanged; прежний общий RankUp остаётся резервным вариантом
для игроков без назначенного announcer. Новые объекты во время игры не создаются.

Проверка: 12 EditMode-тестов и изолированная проверка реальной цепочки
StyleMeter -> PlayerSounds -> AudioSource, мгновенной громкости и отписки.
Интеграционная проверка выполнялась с заглушённым источником.

При сохранении в Git включайте WAV, .meta, аудиоассет, оба новых скрипта,
изменение PlayerSounds и Player.prefab вместе, чтобы ссылки восстановились
на другой машине. Настройщик `AgentScripts/BuildStyleRankAudio.cs` допускает
повторный запуск без создания дубликатов компонента озвучки.
