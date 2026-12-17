# SPA «Комментарии» (dZENcode Test Assignment)

SPA-приложение для публикации и каскадного обсуждения комментариев, реализованное с поэтапным развитием архитектуры от уровня **Junior** до **Middle+**.

## Технологический стек

- **Backend:** ASP.NET Core (.NET 11), Entity Framework Core, Npgsql, SixLabors.ImageSharp, Swashbuckle (Swagger/OpenAPI)
- **Database:** PostgreSQL 17 *(+ схема БД для MySQL Workbench в [`docs/db/`](docs/db/README.md))*
- **Frontend:** React 19 + TypeScript + Vite + DOMPurify
- **Инфраструктура:** Docker, Docker Compose, Nginx, Git (`main`, `dev`, `feature/*`)

## Ключевой функционал (уровень Junior)

- **Таблица корневых комментариев** с пагинацией по **25 записей** и сортировкой по `User Name`, `E-mail`, `Date` (ASC/DESC, по умолчанию — **LIFO**).
- **Каскадные ответы** неограниченной глубины вложенности (`RootId` + `ParentId`, загрузка ветки без N+1).
- **Безопасность и валидация (Client + Server):**
  - Защита от **XSS** (`XmlReader` с `DtdProcessing.Prohibit` + пересборка XHTML на сервере, `DOMPurify` на клиенте, CSP/security-заголовки) и **SQL-инъекций** (EF Core + сортировка по белому списку).
  - Разрешённые HTML-теги: `<a href="" title="">`, `<code>`, `<i>`, `<strong>` с проверкой валидности **XHTML**.
  - Одноразовая картинка-**CAPTCHA** (`SixLabors.ImageSharp` + `IMemoryCache`).
- **AJAX-возможности:** предпросмотр сообщения без перезагрузки (`POST /api/comments/preview`), панель тегов `[i]`, `[strong]`, `[code]`, `[a]`.
- **Работа с файлами:** загрузка изображений (`JPG`, `GIF`, `PNG`, автоматический пропорциональный ресайз до `320×240` и очистка EXIF) и текстовых файлов (`TXT`, до `100 KB`), просмотр в **Lightbox** и модальном окне.
- **Сохранение идентификационных данных клиента** (`UserName`, `Email`, `HomePage`, `IpAddress`, `UserAgent`).

## Структура проекта

```text
SPA/
├── BackEnd/
│   ├── BackEnd.slnx
│   ├── src/
│   │   ├── Comments.Domain/          # Сущности (ClientIdentity, Comment, Attachment) и enum-ы
│   │   ├── Comments.Application/     # Сервисы, контракты, XHTML-валидатор, интерфейсы
│   │   ├── Comments.Infrastructure/  # EF Core + миграции, ImageSharp CAPTCHA/Resize, Storage
│   │   └── Comments.Api/             # Контроллеры REST API, ProblemDetails, Swagger, Dockerfile
│   └── tests/
│       └── Comments.UnitTests/       # Юнит-тесты (xUnit)
├── front-end/                        # React + TypeScript + Vite + Nginx Dockerfile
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
   Миграции EF Core применяются автоматически при старте `api` (`Database__AutoMigrate=true`).

### Доступные адреса после запуска

| Сервис | URL | Учётные данные / Примечание |
| :--- | :--- | :--- |
| **Frontend (SPA)** | `http://localhost:3000` | React + Nginx (`/api/*` проксируется на `api:8080`) |
| **Backend Swagger UI** | `http://localhost:8080/swagger` | Healthcheck: `http://localhost:8080/health` |
| **pgAdmin 4** | `http://localhost:5050` | `admin@example.com` / `admin` (хост БД: `db`, порт `5432`) |
| **PostgreSQL 17** | `localhost:5432` | База `comments_db`, пользователь/пароль `postgres` / `postgres` |

## Локальный запуск для разработки и отладки (гибридный режим)

1. Поднимите только PostgreSQL и pgAdmin в Docker:
   ```bash
   docker compose up -d db pgadmin
   ```
2. Запустите Backend (через Visual Studio по **F5** с профилем `http` или из CLI):
   ```bash
   dotnet run --project BackEnd/src/Comments.Api
   ```
   API и Swagger откроются на `http://localhost:5059/swagger`.
3. В отдельном терминале запустите Frontend:
   ```bash
   cd front-end
   npm install
   ```
   - На Windows PowerShell (прокси на локальный API `5059`):
     ```powershell
     $env:VITE_API_PROXY_TARGET="http://localhost:5059"
     npm run dev
     ```
   - Приложение откроется на `http://localhost:5173`.

## Проверка и тесты

- **Backend (юнит-тесты):**
  ```bash
  dotnet test BackEnd/BackEnd.slnx
  ```
- **Frontend (линтер и production-сборка):**
  ```bash
  cd front-end
  npm run lint
  npm run build
  ```

## Основные API-эндпоинты

- `GET /api/comments?sortBy=createdAt&sortDir=desc&page=1&pageSize=25` — пагинированный список корневых веток с ответами
- `POST /api/comments` (`multipart/form-data`) — публикация комментария/ответа с опциональным файлом
- `POST /api/comments/preview` — серверный предпросмотр и проверка XHTML
- `GET /api/captcha` — получение одноразовой графической CAPTCHA
- `GET /api/attachments/{id}` — скачивание/просмотр вложения

## Дорожная карта развития

1. **Junior (`v1.0-junior`):** Базовое SPA-приложение со всем обязательным функционалом ТЗ, Docker, README, схемой БД для MySQL Workbench, юнит-тестами.
2. **Junior+ (`v2.0-junior-plus`):** `Channel<T>` Queue + `BackgroundService`, кэширование (`IMemoryCache`), Domain Events, WebSocket (`SignalR`).
3. **Middle (`v3.0-middle`):** Redis (Cache / CAPTCHA / SignalR Backplane), Elasticsearch (полнотекстовый поиск), RabbitMQ + MassTransit + Transactional Outbox, GraphQL (HotChocolate + DataLoader), Cloud/Object Storage (MinIO / Azure Blob).
4. **Middle+ (`v4.0-middle-plus`):** Оптимизация под **1 000 000 сообщений и 100 000 пользователей в 24 часа** (`ltree`/Materialized Path, Keyset Pagination, Rate Limiting, нагрузочное тестирование).

## Ветвление в Git

- `main` — стабильные релизы этапов (`v1.0-junior`, `v2.0-junior-plus`, ...).
- `dev` — основная ветка разработки и интеграции фич.
- `feature/*` — изолированные ветки под конкретные задачи.
