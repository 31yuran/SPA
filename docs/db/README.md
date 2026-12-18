# Схема базы данных (`docs/db/`)

## Назначение файлов

- `schema_mysql.sql` — спроектированная ER-схема в MySQL-совместимом синтаксисе для импорта и просмотра в **MySQL Workbench** (требование ТЗ для сравнения спроектированной и реализованной моделей).
- Runtime-СУБД приложения — **PostgreSQL** (контейнер `db` в [docker-compose.yml](../../docker-compose.yml)), таблицы в которой создаются и обновляются через **EF Core Migrations**.

## Таблицы и связи

1. **`client_identities`** — авторы и клиентские идентификационные данные:
   - `user_name` (латиница и цифры), `email`, `home_page` (опционально), `ip_address` (IPv4/IPv6), `user_agent`, `created_at`.
   - Индексы по `user_name` и `email` для сортировки таблицы корневых комментариев.
2. **`comments`** — корневые комментарии и каскадные ответы:
   - `parent_id` (`NULL` для корневых записей) и `root_id` (ID корневого комментария ветки — позволяет загружать всё дерево для 25 корней одним SQL-запросом без N+1).
   - `raw_text` (исходный ввод) и `sanitized_html` (валидный XHTML после серверной проверки/санитизации).
   - Индексы `(parent_id, created_at)` для LIFO-пагинации корней и `(root_id)` для выборки веток.
3. **`attachments`** — вложение к комментарию (`1:0..1`, `UNIQUE (comment_id)`):
   - Либо изображение (`Image`: `JPG/GIF/PNG`, ресайз до `320×240`, сохраняются `width` и `height`), либо текстовый файл (`Text`: `.txt`, до `100 KB`).

## Соответствие типов MySQL → PostgreSQL (EF Core)

| Логический тип | `schema_mysql.sql` (MySQL Workbench) | PostgreSQL (EF Core) |
| :--- | :--- | :--- |
| Идентификатор (`id`, FK) | `CHAR(36)` | `uuid` |
| Дата и время (UTC) | `DATETIME(6)` | `timestamp with time zone` (`timestamptz`) |
| Тип вложения | `ENUM('Image', 'Text')` | `character varying` / `integer` (enum mapping) |
| Текст комментария | `TEXT` | `text` |

## Как открыть и сохранить `.mwb` в MySQL Workbench

1. Откройте **MySQL Workbench**.
2. Перейдите в `File` → `Import` → `Reverse Engineer MySQL Create Script...`.
3. Выберите `SPA/docs/db/schema_mysql.sql`.
4. Включите опцию **`Place imported objects on a diagram`** и нажмите `Execute`.
5. При необходимости выровняйте таблицы на EER-диаграмме и сохраните модель (`File` → `Save Model As...`) как `SPA/docs/db/schema.mwb`.
