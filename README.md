# SPA «Комментарии» (dZENcode Test Assignment)

SPA-приложение для публикации и каскадного обсуждения комментариев, реализованное с поэтапным развитием архитектуры от уровня **Junior** до **Middle+**.

## Технологический стек

- **Backend:** ASP.NET Core (.NET 11), Entity Framework Core
- **Database:** PostgreSQL *(+ схема БД в формате для MySQL Workbench в `docs/db/`)*
- **Frontend:** React + TypeScript (Vite)
- **Инфраструктура:** Docker, Docker Compose, Git (`main`, `dev`, `feature/*`)

## Ключевой функционал (по ТЗ)

- **Таблица корневых комментариев** с пагинацией по **25 записей** и сортировкой по `User Name`, `E-mail`, `Date` (ASC/DESC, по умолчанию — **LIFO**).
- **Каскадные ответы** неограниченной глубины вложенности.
- **Безопасность и валидация (Client + Server):**
  - Защита от **XSS** и **SQL-инъекций**.
  - Разрешённые HTML-теги (`<a href="" title="">`, `<code>`, `<i>`, `<strong>`) с проверкой валидности **XHTML**.
  - Изображение-**CAPTCHA** (латинские буквы и цифры).
- **AJAX-возможности:** предпросмотр сообщения без перезагрузки страницы, панель тегов `[i]`, `[strong]`, `[code]`, `[a]`.
- **Работа с файлами:** загрузка изображений (`JPG`, `GIF`, `PNG`, автоматический пропорциональный ресайз до `320×240`) и текстовых файлов (`TXT`, до `100 KB`), просмотр с эффектом Lightbox.
- **Сохранение идентификационных данных клиента** (имя, email, home page, IP, User-Agent).

## Дорожная карта развития

1. **Junior (`v1.0-junior`):** Базовое SPA-приложение со всем обязательным функционалом ТЗ, Docker, README, схемой БД для MySQL Workbench.
2. **Junior+ (`v2.0-junior-plus`):** `Channel<T>` Queue + `BackgroundService`, кэширование (`IMemoryCache`), Domain Events, WebSocket (`SignalR`).
3. **Middle (`v3.0-middle`):** Redis (Cache / CAPTCHA / SignalR Backplane), Elasticsearch (полнотекстовый поиск), RabbitMQ + MassTransit + Transactional Outbox, GraphQL (HotChocolate + DataLoader), Cloud/Object Storage (Azure / MinIO).
4. **Middle+ (`v4.0-middle-plus`):** Оптимизация под **1 000 000 сообщений и 100 000 пользователей в 24 часа** (`ltree`/Materialized Path, Keyset Pagination, Rate Limiting, нагрузочное тестирование).

## Ветвление в Git

- `main` — стабильные релизы этапов (`v1.0-junior`, `v2.0-junior-plus`, ...).
- `dev` — основная ветка разработки и интеграции фич.
- `feature/*` — изолированные ветки под конкретные задачи.

## Запуск проекта

> Раздел будет дополнен командами `docker compose up --build` и инструкцией локального запуска на Этапе 0 / Junior.
