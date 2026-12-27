# Проект схемы общего аудио произношения

Это схема реализованной миграции 007 и SSDT-проекта. Миграция проверена в SQL Server через Testcontainers, но не применялась к локальной базе владельца. Поведение описано в [спецификации](../../specs/pronunciation-backend.md).

## Связи

```mermaid
erDiagram
    Words ||--o| PronunciationRequests : "durable request, cascades on delete"
    PronunciationRequests }o..o| PronunciationAssets : "resolved identity, no foreign key"
    PronunciationAssets {
        binary32 CacheKey PK
        varbinary IdentityBytes
        varbinary WavData
        tinyint Status
        uniqueidentifier LeaseToken
        datetime2 LeaseExpiresUtc
    }
```

`Words` остаётся персональной таблицей. Запрос привязан к слову владельца и каскадно удаляется вместе с ним. Аудио хранится отдельно, не принадлежит конкретному пользователю и не удаляется при удалении одной карточки. Между таблицами нет FK: ссылка на ассет вычисляется из **текущего** текста и языка после проверки владельца; одна строка аудио может обслуживать много пользователей. Временный запрос не является разрешением на чтение аудио и не даёт клиенту адресовать ассет напрямую.

## Проект DDL

Типы, размеры и ограничения ниже отражают миграцию 007. SQL Server в Testcontainers проверил её повторный запуск и конкурентные операции; SSDT через Visual Studio отдельно не собирался. Фрагмент приведён для обзора; применять следует отдельную миграцию.

```sql
CREATE TABLE dbo.PronunciationAssets
(
    CacheKey binary(32) NOT NULL,
    IdentityBytes varbinary(4096) NOT NULL,
    Locale varchar(10) NOT NULL,
    Engine varchar(32) NOT NULL,
    Voice nvarchar(128) NOT NULL,
    ModelVersion nvarchar(128) NOT NULL,
    OutputProfile varchar(64) NOT NULL,
    Status tinyint NOT NULL,
    WavData varbinary(max) NULL,
    AttemptCount tinyint NOT NULL
        CONSTRAINT DF_PronunciationAssets_Attempts DEFAULT (0),
    NextAttemptUtc datetime2(7) NULL,
    LeaseToken uniqueidentifier NULL,
    LeaseExpiresUtc datetime2(7) NULL,
    LastErrorCode varchar(64) NULL,
    CreatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Created DEFAULT SYSUTCDATETIME(),
    UpdatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Updated DEFAULT SYSUTCDATETIME(),
    LastAccessUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationAssets_Access DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_PronunciationAssets PRIMARY KEY (CacheKey),
    CONSTRAINT CK_PronunciationAssets_Identity
        CHECK (DATALENGTH(IdentityBytes) BETWEEN 1 AND 4096),
    CONSTRAINT CK_PronunciationAssets_Status
        CHECK (Status IN (0, 1, 2, 3, 4)),
    CONSTRAINT CK_PronunciationAssets_Audio CHECK
    (
        (Status = 2 AND WavData IS NOT NULL AND DATALENGTH(WavData) BETWEEN 44 AND 2000000)
        OR (Status <> 2 AND WavData IS NULL)
    ),
    CONSTRAINT CK_PronunciationAssets_Lease CHECK
    (
        (Status = 1 AND LeaseToken IS NOT NULL AND LeaseExpiresUtc IS NOT NULL)
        OR (Status <> 1 AND LeaseToken IS NULL AND LeaseExpiresUtc IS NULL)
    )
);

CREATE INDEX IX_PronunciationAssets_Cleanup
    ON dbo.PronunciationAssets (Status, LastAccessUtc);

CREATE INDEX IX_PronunciationAssets_Stale
    ON dbo.PronunciationAssets (Status, UpdatedUtc);

CREATE TABLE dbo.PronunciationRequests
(
    WordId int NOT NULL,
    Revision bigint NOT NULL CONSTRAINT DF_PronunciationRequests_Revision DEFAULT (1),
    DesiredKey binary(32) NULL,
    Status tinyint NOT NULL,
    AttemptCount tinyint NOT NULL
        CONSTRAINT DF_PronunciationRequests_Attempts DEFAULT (0),
    NextAttemptUtc datetime2(7) NULL,
    LeaseToken uniqueidentifier NULL,
    LeaseExpiresUtc datetime2(7) NULL,
    LastErrorCode varchar(64) NULL,
    CreatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationRequests_Created DEFAULT SYSUTCDATETIME(),
    UpdatedUtc datetime2(7) NOT NULL
        CONSTRAINT DF_PronunciationRequests_Updated DEFAULT SYSUTCDATETIME(),
    CONSTRAINT PK_PronunciationRequests PRIMARY KEY (WordId),
    CONSTRAINT FK_PronunciationRequests_Words FOREIGN KEY (WordId)
        REFERENCES dbo.Words(ID) ON DELETE CASCADE,
    CONSTRAINT CK_PronunciationRequests_Revision CHECK (Revision > 0),
    CONSTRAINT CK_PronunciationRequests_Status
        CHECK (Status IN (0, 1, 2, 3, 4)),
    CONSTRAINT CK_PronunciationRequests_Lease CHECK
    (
        (Status = 1 AND LeaseToken IS NOT NULL AND LeaseExpiresUtc IS NOT NULL)
        OR (Status <> 1 AND LeaseToken IS NULL AND LeaseExpiresUtc IS NULL)
    )
);

CREATE INDEX IX_PronunciationRequests_Claim
    ON dbo.PronunciationRequests (Status, NextAttemptUtc, LeaseExpiresUtc, WordId);
```

Значения `PronunciationAssets.Status`: `0` ожидает генерации; `1` в работе с арендой; `2` готово; `3` ошибка после ограниченных попыток; `4` источник временно недоступен. `PronunciationRequests.Status`: `0` ожидает; `1` обрабатывается; `2` завершён; `3` язык не задан или не поддерживается; `4` ожидание повтора либо исчерпание попыток. Для каждого состояния детали переходов и `LastErrorCode` задаёт приложение; SQL CHECK ограничивает допустимые значения, согласованность аренды и аудиоданных.

`IdentityBytes` — каноническая последовательность из спецификации, **содержащая исходный текст**; она хранится вместе с результатом, чтобы совпадение digest не считалось достаточным без сравнения точных байтов. Сравнение должно учитывать и длину, а не зависеть от регистронезависимой SQL collation или её обработки пробелов. Максимальная длина проверяется до записи. Локаль, имя движка/голоса, версия модели и профиль дублируют части последовательности для диагностики и контроля; рассогласование запрещается логикой записи. Аудио доступно только через авторизованный путь от слова, а не по digest. И digest, и identity могут раскрывать содержимое слова, поэтому не выводятся в пользовательские ошибки и логи.

`DesiredKey` в запросе — последняя разрешённая идентичность, не FK и может быть NULL, пока worker ещё не разрешил язык/голос. При первом чтении старого слова или смене языка/текста сервер может идемпотентно поставить запрос; повторный GET для того же ключа не должен сбрасывать активную аренду. При изменении ключа или слова revision увеличивается и новая работа не может быть отмечена завершённой старым работником. Перед сохранением результата и перед отметкой запроса работник выполняет условное обновление по токену аренды, deadline и revision, где применимо. Проверка только времени без токена недостаточна при повторной аренде.

## Атомарность и конкуренция

- Добавление `Words` и создание запроса — одна SQL-транзакция. Генерация начинается только после commit и не удерживает эту транзакцию. Ошибка недоступного движка не откатывает уже созданное слово.
- Вставка ассета защищена PK `CacheKey`. Проигравшая одновременная вставка повторно читает строку и проверяет точные `IdentityBytes`; она не пытается «исправить» несовпадение. Проверенный ключ охватывает голос и версию.
- Захват следующего запроса и аренда ассета делаются короткими атомарными SQL-операциями с fencing-токенами; синтез выполняется вне транзакции. При отказе узла истекшая аренда может быть выдана заново. Возможны повторные вычисления при истечении аренды, но недопустима публикация устаревшим владельцем; строгое exactly-once выполнение не обещается.
- Очистка готовых ассетов, не прочитанных 30 дней, и старых незавершённых/ошибочных записей идёт ограниченными пачками; при одновременном чтении/удалении запрос либо получает полностью прочитанный WAV, либо корректно заново ставит работу. Проверки RCSI, конкуренции, восстановления и границ состояний обязательны на настоящем SQL Server в Testcontainers.
- Сохранённое аудио может пережить удаление последней карточки; запись становится кандидатом на очистку через 30 дней после последнего использования и может сохраниться дольше при задержке очистки. Это осознанное следствие общего повторного использования и должно быть отражено в политике хранения перед публикацией. Лицензия на используемый результат и производственное применение Silero до релиза не решена.
