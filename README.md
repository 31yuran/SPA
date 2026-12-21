# SPA «Комментарии» (dZENcode)

SPA-приложение для публикации, поиска и каскадного обсуждения комментариев с вложениями, очередями и real-time обновлениями.

## Технологический стек

- **Backend:** ASP.NET Core (`.NET 11`), Entity Framework Core (`Npgsql`), GraphQL (`HotChocolate`), SignalR, `Channel<T>` + `BackgroundService`, `SixLabors.ImageSharp`, Swashbuckle (Swagger/OpenAPI)
- **Database:** PostgreSQL 17 *(+ схема БД для MySQL Workbench в [`docs/db/`](docs/db/README.md))*
- **Cache & CAPTCHA:** Redis 7 *(с фолбэком на `IMemoryCache` при запуске без Redis)*
- **Messaging & Worker:** RabbitMQ 4 + фоновый воркер `Comments.Worker`
- **Search:** Elasticsearch 8.17 (полнотекстовый поиск и подсветка совпадений)
- **Frontend:** React 19 + TypeScript + Vite + `@microsoft/signalr` + `DOMPurify`
- **Инфраструктура:** Docker, Docker Compose, Nginx
- **Тесты:** xUnit + Moq (`Comments.UnitTests`)

## Ключевой функционал

- **Таблица корневых комментариев** с пагинацией по **25 записей** и сортировкой по `User Name`, `E-mail`, `Date` (ASC/DESC, по умолчанию — **LIFO**).
- **Каскадные ответы** неограниченной глубины вложенности (`RootId` + `ParentId`, загрузка ветки без N+1).
- **Real-time уведомления (SignalR):** при публикации нового комментария подключённые клиенты получают событие `CommentCreated` и баннер для обновления списка.
- **Полнотекстовый поиск (RabbitMQ → `Comments.Worker` → Elasticsearch):** после создания комментария событие публикуется в очередь `comments.created`, воркер индексирует текст в Elasticsearch, а поиск на `GET /api/comments/search` возвращает совпадения с `<mark>`-подсветкой.
- **Внутрипроцессная очередь (`Channel<T>` + `BackgroundService`):** фоновая обработка уведомлений об ответах через `Channel.CreateUnbounded<CommentPostProcessJob>()`.
- **GraphQL (`/graphql`):** минимальный пример поверх `ICommentService` и `ICommentSearchService` (запросы `comments`, `searchComments`, мутация `previewComment`, ограничение глубины `MaxQueryDepth = 5`).
- **Безопасность и валидация:**
  - Проверка и пересборка XHTML на сервере через `XDocument.Parse` (`<a>` с `href` http/https и опциональным `title`, `<code>`, `<i>`, `<strong>`, запрет самозакрывающихся тегов, комментариев, CDATA и DTD), `DOMPurify` на клиенте и security-заголовки/CSP.
  - Одноразовая графическая **CAPTCHA** (`SixLabors.ImageSharp` + Redis/`IMemoryCache`).
- **AJAX-возможности:** серверный предпросмотр (`POST /api/comments/preview`), панель тегов `[i]`, `[strong]`, `[code]`, `[a]`.
- **Работа с файлами:** загрузка изображений (`JPG`, `GIF`, `PNG`, пропорциональный ресайз до `320×240` и очистка EXIF) и текстовых файлов (`TXT`, UTF-8 до `100 KB`), просмотр в **Lightbox** и модальном окне.
- **Сохранение данных клиента:** `UserName`, `Email`, `HomePage`, `IpAddress`, `UserAgent`.

## Структура проекта

```text
SPA/
├── BackEnd/
│   ├── BackEnd.slnx
│   ├── src/
│   │   ├── Comments.Domain/          # Простые POCO-сущности (ClientIdentity, Comment, Attachment) и enum-ы
│   │   ├── Comments.Application/     # CommentService, контракты DTO, XhtmlCommentValidator, события и интерфейсы
│   │   ├── Comments.Infrastructure/  # EF Core (EnsureCreatedAsync), Redis/Memory, Channel<T>, RabbitMQ, Elasticsearch, ImageSharp, Storage
│   │   ├── Comments.Api/             # REST-контроллеры, GraphQL, SignalR Hub, ExceptionHandlingMiddleware, Swagger
│   │   └── Comments.Worker/          # Фоновый сервис-консьюмер RabbitMQ → Elasticsearch
│   └── tests/
│       └── Comments.UnitTests/       # Юнит-тесты (xUnit + Moq)
├── front-end/                        # React + TypeScript + Vite + SignalR + DOMPurify + Nginx
├── docs/db/                          # Схема БД для MySQL Workbench (schema_mysql.sql)
├── docker-compose.yml
└── .env.example
```

## Запуск проекта с нуля (Docker Compose)

> Требуется установленный **Docker** (с поддержкой `docker compose`).

1. Клонируйте репозиторий и перейдите в папку проекта:
   ```bash
   git clone https://github.com/31yuran/SPA.git
   cd SPA
   ```
2. *(Опционально)* При необходимости переопределите порты или пароли в `.env` на основе `.env.example` (по умолчанию всё настроено для запуска без `.env`).
3. Соберите и запустите все сервисы:
   ```bash
   docker compose up -d --build
   ```
   Схема БД создаётся автоматически при старте `api` через `EnsureCreatedAsync` (`Database__AutoMigrate=true`).
   *(Если запускаете после старой схемы БД, предварительно очистите volume: `docker compose down -v`.)*

### Доступные адреса после запуска

| Сервис | URL / Порт | Учётные данные / Примечание |
| :--- | :--- | :--- |
| **Frontend (SPA)** | `http://localhost:3000` | React + Nginx (`/api/*` и `/hubs/*` проксируются на `api:8080`) |
| **Backend Swagger UI** | `http://localhost:8080/swagger` | Healthcheck: `http://localhost:8080/health` |
| **GraphQL UI** | `http://localhost:8080/graphql` | Встроенный UI (в режиме `Development`) |
| **pgAdmin 4** | `http://localhost:5050` | `admin@example.com` / `admin` (хост БД: `db`, порт `5432`) |
| **PostgreSQL 17** | `localhost:5432` | База `comments_db`, пользователь/пароль `postgres` / `postgres` |
| **Redis 7** | `localhost:6379` | Кэш страниц комментариев и коды CAPTCHA |
| **RabbitMQ Management** | `http://localhost:15672` | `guest` / `guest` (AMQP порт `5672`) |
| **Elasticsearch 8.17** | `http://localhost:9200` | Индекс `comments` |

## Локальный запуск для разработки и отладки (гибридный режим)

1. Поднимите инфраструктуру в Docker (PostgreSQL, pgAdmin, Redis, Elasticsearch, RabbitMQ и Worker):
   ```bash
   docker compose up -d db pgadmin redis elasticsearch rabbitmq worker
   ```
2. Запустите Backend (через Visual Studio по **F5** с профилем `http` или из CLI):
   ```bash
   dotnet run --project BackEnd/src/Comments.Api
   ```
   - Swagger: `http://localhost:5059/swagger`
   - GraphQL UI: `http://localhost:5059/graphql`
3. В отдельном терминале запустите Frontend:
   ```bash
   cd front-end
   npm install
   npm run dev:5059
   ```
   Приложение откроется на `http://localhost:5173`.

## Проверка и тесты

- **Backend (сборка и юнит-тесты):**
  ```bash
  dotnet build BackEnd/BackEnd.slnx
  dotnet test BackEnd/BackEnd.slnx
  ```
- **Frontend (линтер и production-сборка):**
  ```bash
  cd front-end
  npm run lint
  npm run build
  ```

## Основные эндпоинты API

- `GET /api/comments?sortBy=createdAt&sortDir=desc&page=1&pageSize=25` — пагинированный список корневых веток с ответами
- `GET /api/comments/search?q=...&limit=20` — поиск комментариев через Elasticsearch
- `POST /api/comments` (`multipart/form-data`) — публикация комментария/ответа с опциональным файлом
- `POST /api/comments/preview` — серверный предпросмотр и проверка XHTML
- `GET /api/captcha` — получение одноразовой графической CAPTCHA
- `GET /api/attachments/{id}` — скачивание/просмотр вложения
- `WS /hubs/comments` — SignalR Hub (`CommentCreated`)
- `POST /graphql` — GraphQL (`comments`, `searchComments`, `previewComment`)
