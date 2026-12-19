# Pulse Browe

Pulse Browe — простой браузер для Windows на WPF и Microsoft Edge WebView2.

## Возможности

- Google при запуске; если DNS недоступен, показывается локальная страница Pulse Browe.
- Новая вкладка через `+` или `Ctrl+T`, закрытие через `Ctrl+W`.
- Поиск в адресной строке и кнопка проверки обновлений GitHub Releases.
- Обновление скачивается архивом `PulseBroweWindows.zip`; приложение проверяет SHA-256. После загрузки закрой браузер и распакуй архив поверх текущих файлов.

## Сборка локально

Нужен .NET 8 SDK для Windows. Открой `src/PulseBrowe/PulseBrowe.csproj` в Visual Studio или выполни:

```powershell
dotnet publish src/PulseBrowe/PulseBrowe.csproj -c Release -r win-x64 --self-contained true -o publish
```

Для работы веб-страниц необходим Microsoft Edge WebView2 Runtime.

## Выпуск новой версии

Создай публичный GitHub-репозиторий и загрузи туда исходники. Для выпуска версии создай тег, например `v1.0.1`, и отправь его:

```powershell
git tag v1.0.1
git push origin v1.0.1
```

GitHub Actions соберёт `PulseBroweWindows.zip` и приложит к Release. В приложении нажми кнопку со стрелкой вниз и введи ссылку репозитория, например `github.com/имя/PulseBrowe`.

