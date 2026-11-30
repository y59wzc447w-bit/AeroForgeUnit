# AeroForge для iPhone — сборка и TestFlight

## Что настроено

- Unity 2022.3.72f1 с iOS UIScene lifecycle.
- iPhone, альбомная ориентация, IL2CPP.
- Два экранных стика: левый — тангаж/крен, правый — рыскание/тяга.
- Свайп и щипок двумя пальцами управляют камерой конструктора и свободного редактора.
- GitHub Actions экспортирует неподписанный Xcode-проект как artifact **AeroForge-iPhone-Xcode**.

## Как отправить в TestFlight

1. Открой GitHub → Actions → **Build AeroForge for iPhone (Xcode project)**.
2. Дождись зелёного статуса и скачай artifact **AeroForge-iPhone-Xcode**.
3. Распакуй ZIP на Mac и открой `Unity-iPhone.xcodeproj` в Xcode 26 или новее.
4. В Xcode открой **Signing & Capabilities**, выбери свою Team и проверь Bundle Identifier `com.aeroforge.game`.
5. Если идентификатор занят, поменяй его в `Assets/Editor/IOSBuild.cs` и пересобери проект.
6. Выбери **Any iOS Device (arm64)** → **Product → Archive** → **Distribute App → App Store Connect → Upload**.
7. После обработки сборки открой App Store Connect → TestFlight и добавь внутренних или внешних тестировщиков.

Для TestFlight нужен активный Apple Developer Program, приложение в App Store Connect и Mac с Xcode. CI пока делает Xcode-проект, но не подписанный IPA: Apple Distribution certificate, provisioning profile и App Store Connect API key не добавляются в публичный репозиторий.

## Почему Unity обновлена

Проект переведён с 2022.3.20f1 на **2022.3.72f1**: начиная с этой версии добавлена поддержка iOS UIScene lifecycle. Для загрузки в App Store Connect требуется сборка Xcode 26+ с SDK iOS 26+.
