# AeroForge для Android — установка APK

## Что настроено

- Сборка ARM64 для современных Android-телефонов.
- Альбомная ориентация, IL2CPP, OpenGL ES 3.
- Те же два сенсорных стика, что и на iPhone.
- APK создаётся автоматически в GitHub Actions как artifact **AeroForge-Android-APK**.

## Скачать и установить

1. Открой GitHub → Actions → **Build AeroForge for Android (APK)**.
2. Дождись зелёного статуса и скачай artifact **AeroForge-Android-APK**.
3. Распакуй ZIP и перенеси `AeroForge-vX.Y.Z-Android-ARM64.apk` на телефон.
4. Открой APK на телефоне и разреши установку приложений из этого источника.
5. Установи AeroForge. Для обновления поверх предыдущей установки подпись APK должна совпадать; CI пока использует стандартный Unity debug keystore.

## Google Play

Этот APK предназначен для прямой установки и тестов. Для публикации в Google Play понадобится AAB, target API 36 и собственный upload keystore. По требованиям Google Play с 31 августа 2026 года новые приложения и обновления должны target Android 16 / API 36. Не загружай debug APK как релиз в Play Console.
