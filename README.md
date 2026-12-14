# Cogni Backend & Chat Platform 🧠💬

Бэкенд-платформа проекта Cogni, включающая основной сервис бизнес-логики (профили, MBTI-тестирование, посты, статьи, теги и связи), сервис обмена сообщениями в реальном времени на базе SignalR, а также вспомогательный frontend-клиент для тестирования чата.

---

## 🚀 Быстрый запуск (Quick Start)

Для локальной разработки и тестирования используется **Docker Compose**. Он поднимает всю необходимую инфраструктуру (PostgreSQL, Redis, RabbitMQ, MinIO) и сервисы приложения.

### Предварительные требования
* [Docker Desktop](https://www.docker.com/products/docker-desktop/) (запущенный)
* PowerShell (или совместимый терминал)
* *(Опционально)* [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) — только если планируется запуск бэкенда без Docker.

---

### Вариант 1: Запуск через Docker Compose (Рекомендуемый)

1. **Проверьте конфигурацию секретов**  
   Убедитесь в наличии файла `dockerized.secrets.json` в корне проекта.  
   Compose автоматически монтирует его в оба backend-контейнера (`dev_cogni` и `dev_chat_service`) как `secrets.json`.

2. **Инициализируйте MinIO**
   Запустите из корня проекта:
   ```powershell
   docker compose -f compose.dev.yml up minio-init
   ```
   Сервис дождётся готовности MinIO, создаст бакеты chat-files и cogni-media, а также настроит публичное чтение для cogni-media.
   После успешной инициализации контейнер завершится с кодом 0. Это нормальное поведение.

3. **Запустите бэкенд и инфраструктуру**  
   Из корня проекта выполните:
   ```powershell
   # Запуск с выводом логов в консоль:
   docker compose -f compose.dev.yml up dev_cogni dev_chat_service

   # Или запуск в фоновом режиме (-d):
   docker compose -f compose.dev.yml up dev_cogni dev_chat_service -d
   ```
   > ℹ️ **Примечание:** При первом запуске с активным VPN скачивание базовых образов может потребовать больше времени или повторной попытки.

4. **Заполните базу тестовыми данными (сидирование)**  
   После успешного старта контейнеров накатите тестовые профили:
   ```powershell
   .\Cogni\seed-dev.ps1 -Password "CogniDemo123!"
   ```

5. **Запустите frontend для отладки чатов (опционально)**  
   Фронтенд запускается в режиме Compose Watch (с авто-синхронизацией изменений кода):
   ```powershell
   docker compose -f compose.dev.yml watch dev_chat_frontend
   ```

---

### Вариант 2: Локальный запуск бэкенда (.NET SDK) + Инфраструктура в Docker

Если вы хотите отлаживать C# код непосредственно в Visual Studio / Rider или через `dotnet run`:

1. Поднимите инфраструктуру:
   ```powershell
   docker compose -f compose.dev.yml up postgres redis rabbitmq minio -d
   ```
2. Инициализируйте MinIO:
   ```powershell
   docker compose -f compose.dev.yml up minio-init
   ```
3. Скопируйте файл `localdev.secrets.json` в проекты как `secrets.json`:
   * В папку `Cogni/secrets.json`
   * В папку `ChatService/secrets.json`
4. Запустите каждый бэкенд в отдельном терминале:
   В первом терминале:
   ```powershell
   dotnet run --project ChatService/ChatService.csproj
   ```
   Во втором терминале:
   ```powershell
   dotnet run --project Cogni/Cogni.csproj
   ```

---

### Полезные команды при разработке

* **Просмотр логов сервисов:**
  ```powershell
  docker compose -f compose.dev.yml logs -f dev_cogni
  docker compose -f compose.dev.yml logs -f dev_chat_service
  ```
* **Перезапуск backend-сервисов после изменения C#-кода:**  
  Контейнеры `dev_cogni` и `dev_chat_service` используют `dotnet run` (без `dotnet watch`). Исходники примонтированы через volumes. После изменения кода перезапустите контейнеры:
  ```powershell
  docker compose -f compose.dev.yml restart dev_cogni dev_chat_service
  ```
* **Остановка всех контейнеров:**
  ```powershell
  docker compose -f compose.dev.yml down
  ```
* **Сборка ChatService**:
  ```powershell
  docker compose -f compose.dev.yml run --rm --no-deps --entrypoint sh dev_chat_service -c "dotnet build"
  ```

---

## 🌐 Порты и доступ к сервисам

| Сервис / Интерфейс | Адрес / URL | Описание | Учётные данные (по умолчанию) |
|---|---|---|---|
| **Cogni API (Swagger)** | [http://localhost:5279/swagger](http://localhost:5279/swagger) | Swagger UI основного сервиса | — |
| **ChatService (Swagger)** | [http://localhost:5108/swagger](http://localhost:5108/swagger) | Swagger UI чат-сервиса & SignalR Docs | — |
| **SignalR Chat Hub** | `ws://localhost:5108/chat/hub` | WebSocket/SignalR хаб общения | JWT Bearer |
| **Chat Dev Frontend** | [http://localhost:5173](http://localhost:5173) | Vite SPA для тестирования чата | — |
| **RabbitMQ Management UI**| [http://localhost:15672](http://localhost:15672) | Панель управления очередями RabbitMQ | `user` / `password` |
| **MinIO Console / S3** | [http://localhost:9000](http://localhost:9000) (API), [http://localhost:9001](http://localhost:9001) (UI) | S3-совместимое файловое хранилище | `admin` / `password123` |
| **PostgreSQL** | `localhost:5004` | База данных Cogni (`cogni`) | `user` / `password` |
| **Redis** | `localhost:5002` | In-memory хранилище сессий и кеша | `user` / `password` |
| **HAProxy (Production)** | `http://localhost:9100` | Балансировщик нагрузки и reverse proxy | — |

---

## 📁 Структура проекта

```text
CogniProject/
├── Cogni/                   # Основной сервис бизнес-логики (ASP.NET Core Web API)
│   ├── Abstractions/        # Интерфейсы сервисов и репозиториев
│   ├── Authentication/      # Логика аутентификации и хэширования паролей
│   ├── Contracts/           # DTO и контракты взаимодействия
│   ├── Controllers/         # API-контроллеры (пользователи, посты, статьи, теги, MBTI)
│   ├── Migrations/          # Миграции Entity Framework Core для PostgreSQL
│   ├── Models/              # Модели данных и DTO
│   ├── Repositories/        # Репозитории доступа к данным через EF Core
│   ├── Services/            # Сервисный слой бизнес-логики и сидер БД
│   ├── seed-dev.ps1         # PowerShell-скрипт для заполнения базы тестовыми данными
│   ├── Dockerfile / .dev    # Dockerfile для production и development
│   └── Program.cs           # Точка входа основного приложения
│
├── ChatService/             # Микросервис реального времени (SignalR Hub + Web API)
│   ├── Abstractions/        # Интерфейсы репозиториев и хаба
│   ├── Controllers/         # ChatHubController (SignalR Hub) и FilesController (загрузка в MinIO)
│   ├── Models/              # DTO чата, событий и полезной нагрузки
│   ├── Repository/          # Хранилище сообщений в БД и кеш-репозиторий в Redis
│   ├── Services/            # HubService и ConsumerService (обработка сообщений RabbitMQ)
│   ├── SwaggerExt/          # Документирование SignalR в Swagger UI
│   ├── Dockerfile / .dev    # Dockerfile для production и development
│   └── Program.cs           # Точка входа сервиса чата
│
├── Shared/                  # Общая библиотека (.NET Class Library)
│   ├── Database/
│   │   ├── Context/         # CogniDbContext (контекст базы данных EF Core)
│   │   └── Entities/        # Модели сущностей БД (User, Chat, Message, Post, Article, Hobby и др.)
│   └── Jwt/                 # Компоненты генерации, валидации и middleware для JWT
│
├── ChatDevFrontend/         # Тестовый клиент чата (Vite + JavaScript + Tailwind CSS)
│   ├── src/                 # Исходный код SPA (работа с SignalR, отображение диалогов)
│   ├── Dockerfile / .dev    # Dockerfile сборки и dev-сервера с поддержкой compose watch
│   └── package.json         # Зависимости фронтенда (@microsoft/signalr, tailwindcss, vite)
│
├── haproxy/                 # Балансировщик и reverse proxy для production
│   └── haproxy.cfg          # Конфигурация маршрутизации запросов между фронтендом и бэкендами
│
├── compose.dev.yml          # Docker Compose для локальной разработки (монтирование исходников, debug)
├── compose.prod.yml         # Docker Compose для релизного развёртывания (HAProxy, production build)
├── dockerized.secrets.json  # Конфигурация строк подключения для контейнеров Docker
├── localdev.secrets.json    # Конфигурация строк подключения для запуска на хосте (127.0.0.1)
└── Cogni.sln                # Файл решения Visual Studio / Rider
```

### Пояснения к основным модулям:

* **`Cogni`** — ядро системы. Отвечает за регистрацию и авторизацию пользователей (с отзывом активных refresh-сессий при смене пароля), хранение профилей, прохождение тестов MBTI и расчёт матрицы совместимости 16×16, ленту постов с курсорной пагинацией и кешированием реакций в Redis, публикации статей, каталог категорий хобби и тегов, управление списком друзей и подписчиков.
* **`ChatService`** — изолированный сервис для обмена сообщениями. Использует SignalR (WebSockets) для мгновенной доставки сообщений, Redis для хранения активных соединений и состояний, RabbitMQ для брокера событий и MinIO для хранения медиафайлов и вложений сообщений.
* **`Shared`** — разделяемый проект, исключающий дублирование кода. Содержит общую схему базы данных PostgreSQL (`CogniDbContext`), описание сущностей БД (включая `User`, `Chat`, `Message`, `Post`, `Like`, `Article`, `MbtiCompatibility`, `Hobby`, `Tag` и др.) и общую логику подписания и проверки JWT-токенов.
* **`ChatDevFrontend`** — легковесный стенд, позволяющий разработчикам тестировать подключение к хабу, обмен сообщениями и загрузку файлов без необходимости поднимать полномасштабный клиентский интерфейс.

---

## ✨ Ключевые возможности и обновлённые эндпоинты

### Совместимость типов личности MBTI (16×16)
* При применении миграций EF Core автоматически создаётся таблица `mbti_compatibility` и заполняется эталонная матрица из 256 пар совместимости (`20261116151621_AddMbtiCompatibilityTable` и `20261208163500_SeedMbtiCompatibilityMatrix`).
* `GET /Mbti/GetCompatibility?typeA=INTJ&typeB=ENFP` — получение процента совместимости между двумя типами MBTI.
* `GET /Mbti/GetCompatibilityWithUser?targetUserId={id}` — расчёт совместимости текущего авторизованного пользователя с другим профилем (требуется JWT).
* `POST /User/GetRandomUsers?sortByCompatibility=true` и `POST /User/SearchUserByNameAndMbti?sortByCompatibility=true` — опциональное ранжирование рекомендаций и поиска по убыванию процента сходимости (поле `compatibilityPercentage` в `FriendDto`).

### Лента постов и кеширование реакций
* **Курсорная пагинация ленты:** `POST /Post/GetAllUserPost?id={userId}&limit=20&cursor={lastPostId}` (`limit` от 1 до 100, `cursor` > 0).
* **Пакетная выборка и Redis-кеш:** реакции и статусы текущего пользователя загружаются пакетно без N+1 запросов, а агрегированные счётчики кешируются в Redis-хеше `post:reactions:{postId}` (атомарное обновление через Lua-скрипты при `POST /Post/ToggleReaction`, с автоматическим фоллбеком в PostgreSQL при недоступности Redis).

### Безопасность сессий и медиафайлы
* **Отзыв refresh-токенов:** все активные refresh-токены пользователя учитываются в Redis Set `user_refresh_tokens:{userId}`. При смене пароля (`PUT /User/ChangePassword`) все ранее выданные refresh-токены немедленно отзываются, а `GET /Token/Refresh` проверяет наличие токена в активном наборе.
* **Медиахранилище MinIO:** загрузка, замена и удаление аватаров, баннеров и вложений постов/статей работают напрямую через S3-совместимое хранилище MinIO (`cogni-media`); при замене или удалении баннера (`PUT /User/ChangeBanner`, `DELETE /User/RemoveBanner`) старый объект удаляется из бакета.

---

### Хранилище
В проекте используется MinIO-совместимое S3-хранилище Silo для хранения пользовательских изображений и файловых вложений.

В проекте используются два отдельных бакета:
| Бакет | Назначение | Доступ |
| :---- | -------- | :---- |
| `cogni-media` | Аватары пользователей, баннеры и другие изображения основного сервиса Cogni | Публичное чтение (download) |
| `chat-files` | Файловые вложения и медиафайлы ChatService | Политика доступа ChatService; minio-init её не изменяет |

Важно: бакеты разделены намеренно. Cogni и ChatService используют общее хранилище, но работают с разными пространствами объектов. Не следует загружать пользовательские аватары и баннеры в `chat-files` или менять его политику доступа при настройке `cogni-media`.

В `compose.dev.yml` и `compose.prod.yml` определены два сервиса:
- `minio` — запускает Silo, предоставляет S3-совместимый API и веб-консоль.
- `minio-init` — одноразовый сервис первоначальной настройки хранилища.

При запуске `minio-init`:
1. Ожидает, пока MinIO перейдёт в состояние `Healthy`.
2. Подключается к хранилищу с помощью утилиты `mc`.
3. Создаёт бакеты `chat-files` и `cogni-media`, если они ещё не существуют.
4. Включает анонимное чтение объектов в бакете `cogni-media`.
```powershell
docker compose -f compose.dev.yml up minio-init
```

После успешного выполнения контейнер `minio-init` завершает работу с кодом `0`. Повторный запуск безопасен: существующие бакеты не пересоздаются.

Настройки MinIO задаются в dockerized.secrets.json и localdev.secrets.json в секции Minio.
Пример конфигурации:
```json
{
  "Minio": {
    "Endpoint": "minio:9000",
    "AccessKey": "your-access-key",
    "SecretKey": "your-secret-key",
    "PublicUrl": "http://localhost:9000"
  }
}
```
- `Endpoint` — адрес S3 API, по которому backend подключается к хранилищу. 
  В Docker Compose используется `minio:9000`, при локальном запуске .NET на хосте — `127.0.0.1:9000`.
- `PublicUrl` — внешний базовый адрес, который используется для формирования URL изображений. 
  Он должен быть доступен клиентскому браузеру. Для локальной разработки обычно используется `http://localhost:9000`.
- `AccessKey` и `SecretKey` — учётные данные для подключения backend к хранилищу.

Веб-консоль Silo доступна по адресу: [http://localhost:9001](http://localhost:9001)
S3 API доступен по адресу: [http://localhost:9000](http://localhost:9000)


---

## 🗄️ Миграции и тестовые данные

### Автоматическое применение миграций
В dev-конфигурации для `dev_cogni` установлена переменная окружения `MIGRATE=true`. При запуске контейнера Entity Framework Core автоматически применяет все новые миграции к базе данных PostgreSQL, включая создание и наполнение каталога тегов, таблицы `mbti_compatibility` и матрицы совместимости MBTI (256 записей).

### Создание новой миграции
Для создания миграции требуется установленная утилита `dotnet-ef`. Выполните команду из корня `CogniProject`:

```powershell
dotnet ef migrations add <MigrationName> --project Cogni/Cogni.csproj --startup-project Cogni/Cogni.csproj
```

При следующем запуске `dev_cogni` миграция применится автоматически.  
Применить её вручную к запущенной БД можно командой:

```powershell
dotnet ef database update --project Cogni/Cogni.csproj --startup-project Cogni/Cogni.csproj
```

### Наполнение базы тестовыми данными (Seeding)
После запуска контейнера `dev_cogni` наполните таблицы демонстрационными данными:

```powershell
.\Cogni\seed-dev.ps1 -Password "NewDemoPassword"
```

* Скрипт **идемпотентный**: повторный вызов не создает дубликатов.
* Перед заполнением скрипт автоматически валидирует и применяет миграции.
* Создаёт данные во всех таблицах базы (пользователи, профили, статьи, посты, теги и категории хобби). Фотографии подставляются тестовыми URL. Для локального сидирования отдельный аккаунт внешнего сервиса хранения изображений не требуется.
* По умолчанию для всех аккаунтов задаётся пароль: `CogniDemo123!` (или значение, переданное в параметре `-Password`).

#### Предустановленные тестовые пользователи:
* `alex.demo@cogni.local`
* `maya.demo@cogni.local`
* `anna.demo@cogni.local`
* `ivan.demo@cogni.local`
* `olga.demo@cogni.local`
* `max.demo@cogni.local`
* `kate.demo@cogni.local`
* `dmitry.demo@cogni.local`



