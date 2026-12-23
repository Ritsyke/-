# Устройство приложения

## Навигация

```mermaid
flowchart LR
 M[Главное окно] --> A[Обзор]
 M --> J[Журнал операций]
 M --> B[Бюджеты и цели]
 M --> R[Статистика]
 M --> D[Справочники]
 A --> E[Редактор]
 J --> E
 B --> E
 D --> E
 E -->|Успешная запись| F[Обновление текущей страницы]
 J --> P[Выбор периода]
 R --> P
```

## Связи SQLite

```mermaid
erDiagram
 Account ||--o{ Entry : "основной счёт"
 Account o|--o{ Entry : "получатель"
 Category o|--o{ Entry : "классификация"
 Category o|--o{ Category : "родитель"
 Category o|--o{ Budget : "область"
 Goal o|--o{ Entry : "накопление"
 Account {
   int Id PK
   string Name
   long Opening
   bool Archived
   bool Deleted
 }
 Category {
   int Id PK
   string Name
   int Kind
   string Color
   int ParentId FK
   bool Deleted
 }
 Entry {
   int Id PK
   date Date
   int Kind
   long Amount
   int AccountId FK
   int DestinationId FK
   int CategoryId FK
   int GoalId FK
   string Comment
   string NormalizedComment
 }
 Budget {
   int Id PK
   date Month
   long Limit
   int CategoryId FK
 }
 Goal {
   int Id PK
   string Name
   long Target
   date Deadline
 }
```

Связи используют RESTRICT. У каждой операции есть один основной счёт. Доход и расход требуют категорию своего типа, перевод требует другой счёт, взнос требует цель. Остальные необязательные ссылки равны NULL. У общего лимита CategoryId равен NULL. Индексы по (Month, CategoryId) и по Month для NULL обеспечивают уникальность. В журнале применяется индекс по (Date, Id). Подстрока проверяется по NormalizedComment с приведением поисковой строки к верхнему регистру в C#.

## Где показать требования

| ТЗ | Реализация | Как проверить |
|---|---|---|
| Ф1 | DirectoryViewModel, FinanceService.Balances | Изменить начальный остаток, отправить счёт в архив и вернуть |
| Ф2 | FinanceService.Save(Category) | Добавить «Такси» к «Транспорту», проверить запрет третьего уровня |
| Ф3 | EditorViewModel.Save, SqliteStore.Save | Исправить сумму перевода, сравнить оба остатка, удалить перевод |
| Ф4 | FinanceService.Spending, Progress.Level | Лимит 100 ₽, суммы 80, 81, 100, 101 ₽ |
| Ф5 | JournalViewModel, SqliteStore.ReadPage | Поиск «МАРКЕТ», выбор получателя, смена периода |
| Ф6 | FinanceService.Distribution, ChartConverter | Сверить доли и чистый баланс по примеру |
| Ф7 | PlansViewModel.Contribute, SqliteStore.Savings | Внести 2 500 ₽ на цель 10 000 ₽ |
| Ф8 | SqliteStore, FinanceContext, FinanceService.CategoryName | Удалить категорию, повторно открыть журнал и проверить «Без категории» |

## Последовательность сохранения

```mermaid
sequenceDiagram
 participant V as EditorWindow
 participant VM as EditorViewModel
 participant S as FinanceService
 participant DB as SqliteStore
 V->>VM: SaveCommand
 VM->>VM: Разбор суммы и даты
 VM->>S: Save(Entry)
 S->>S: Проверка типа и ссылок
 alt Есть ошибка правила
 S-->>VM: RuleError
 VM-->>V: Сообщение у поля
 else Данные корректны
 S->>DB: Save
 DB->>DB: BeginTransaction, SaveChanges, Commit
 DB-->>S: Успех
 S-->>VM: Успех
 VM-->>V: Saved
 end
```
