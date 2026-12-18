-- MySQL 8.0+ compatible DDL for importing into MySQL Workbench
-- (File -> Import -> Reverse Engineer MySQL Create Script...)
-- Runtime database in the application is PostgreSQL (managed via EF Core migrations).

CREATE SCHEMA IF NOT EXISTS comments_db
  DEFAULT CHARACTER SET utf8mb4
  COLLATE utf8mb4_unicode_ci;

USE comments_db;

CREATE TABLE IF NOT EXISTS client_identities (
  id CHAR(36) NOT NULL,
  user_name VARCHAR(100) NOT NULL,
  email VARCHAR(255) NOT NULL,
  home_page VARCHAR(500) NULL,
  ip_address VARCHAR(45) NOT NULL,
  user_agent VARCHAR(512) NOT NULL,
  created_at DATETIME(6) NOT NULL,
  PRIMARY KEY (id),
  INDEX idx_client_identities_user_name (user_name),
  INDEX idx_client_identities_email (email)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS comments (
  id CHAR(36) NOT NULL,
  parent_id CHAR(36) NULL,
  root_id CHAR(36) NULL,
  author_id CHAR(36) NOT NULL,
  raw_text TEXT NOT NULL,
  sanitized_html TEXT NOT NULL,
  depth INT NOT NULL DEFAULT 0,
  created_at DATETIME(6) NOT NULL,
  PRIMARY KEY (id),
  INDEX idx_comments_parent_created_at (parent_id, created_at),
  INDEX idx_comments_root_id (root_id),
  INDEX idx_comments_author_id (author_id),
  CONSTRAINT fk_comments_author
    FOREIGN KEY (author_id) REFERENCES client_identities (id)
    ON DELETE RESTRICT
    ON UPDATE CASCADE,
  CONSTRAINT fk_comments_parent
    FOREIGN KEY (parent_id) REFERENCES comments (id)
    ON DELETE CASCADE
    ON UPDATE CASCADE,
  CONSTRAINT fk_comments_root
    FOREIGN KEY (root_id) REFERENCES comments (id)
    ON DELETE CASCADE
    ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS attachments (
  id CHAR(36) NOT NULL,
  comment_id CHAR(36) NOT NULL,
  attachment_type ENUM('Image', 'Text') NOT NULL,
  original_file_name VARCHAR(255) NOT NULL,
  stored_file_name VARCHAR(255) NOT NULL,
  content_type VARCHAR(100) NOT NULL,
  size_bytes BIGINT NOT NULL,
  width INT NULL,
  height INT NULL,
  created_at DATETIME(6) NOT NULL,
  PRIMARY KEY (id),
  UNIQUE INDEX uq_attachments_comment_id (comment_id),
  UNIQUE INDEX uq_attachments_stored_file_name (stored_file_name),
  CONSTRAINT fk_attachments_comment
    FOREIGN KEY (comment_id) REFERENCES comments (id)
    ON DELETE CASCADE
    ON UPDATE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
