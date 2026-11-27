# AeroForge — Unity 3D prototype

Стартовый прототип игры-конструктора летательной техники. Это не копия BeamNG.drive и не полноценная симуляция разрушений: здесь есть модульная сборка, базовая физика полёта и испытательная площадка.

## Как открыть

1. Установи Unity Hub и Unity 2022.3.20f1.
2. В Unity Hub нажми Add → Add project from disk и выбери папку проекта.
3. Открой проект в Unity. Сцена для игры создаётся автоматически в Windows build workflow.
4. Для локального запуска создай пустую сцену и нажми Play.

## Возможности прототипа

- 3D-площадка с полосой для испытаний.
- Конструктор: пары крыльев, двигатели, до четырёх роторов, батареи, хвостовое оперение и камера.
- Сборка самолётов и квадрокоптеров из модулей.
- Сохранение и загрузка последней конструкции через PlayerPrefs.
- Режим испытаний с управлением и камерой преследования.

## Управление в полёте

- W / S — тангаж.
- A / D — крен.
- Q / E — рыскание.
- Shift — полный газ.
- Ctrl — уменьшенная тяга.

## Ограничения

Физика полёта упрощённая. Детали добавляются кнопками, а не свободным перетаскиванием мышью. Сохранение хранит одну последнюю конструкцию.

## Сборка Windows EXE через GitHub Actions

В репозитории есть workflow **Build AeroForge for Windows** в файле .github/workflows/build-windows.yml. Он собирает Windows x64 Player, упаковывает AeroForge.exe вместе с папкой AeroForge_Data, публикует ZIP как Actions Artifact и прикрепляет его к GitHub Release.

Для сборки нужна лицензия Unity. Для Unity Personal активируй её в Unity Hub, затем в репозитории открой Settings → Secrets and variables → Actions и добавь secrets:

- UNITY_LICENSE — полное содержимое файла Unity_lic.ulf;
- UNITY_EMAIL — email Unity Account;
- UNITY_PASSWORD — пароль Unity Account.

Файл лицензии Windows обычно находится в C:\ProgramData\Unity\Unity_lic.ulf. Не отправляй лицензию или пароль в чат и не добавляй их в git.

Затем открой вкладку Actions, выбери Build AeroForge for Windows, нажми Run workflow и оставь тег v0.1.0 (либо введи новый). После успешной сборки ZIP появится в Actions → Artifacts и в Releases.
