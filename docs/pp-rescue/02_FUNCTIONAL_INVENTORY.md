# Инвентаризация функций

IMPLEMENTED означает наличие рабочего пути и воспроизведение на целевой сборке .NET 11. PARTIAL обозначает указанную границу охвата. BROKEN применяется к воспроизведённому отказу. NOT_IMPLEMENTED относится к отсутствующему механизму в исследованной поставке. NOT_VERIFIED обозначает недостаток доказательств. Статус целевой среды приведён отдельно. [Логи](12_TEST_RESULTS.md).

| Функция и вход | Выход и реализация | Статус и граница |
|---|---|---|
| Карточка организации, процессы и система | Organizations.Select/Validate, InformationSystems.Reasons, единый ID системы | IMPLEMENTED, включая одноимённые объекты |
| Применимость по категории, классу, уровню и признакам | ComplianceSelection.Explain/Sync, список решений с причиной, фактами и основанием | IMPLEMENTED для программной модели. PARTIAL по юридической полноте |
| Объединение требований | ComplianceProfiles.Build/Rebuild, общий ключ и отдельные ссылки | IMPLEMENTED. Обоснование объединения проверяет специалист |
| История смены профиля | ComplianceChanges.Track/Retired, версии и возврат материалов | IMPLEMENTED для проверенных переходов, включая III → II |
| Изоляция исторических данных при переносе | Organizations.MoveObject и проверка архива | IMPLEMENTED после исправления, для объекта с историей требуется отдельная карточка нового владельца |
| Документы-доказательства | EvidenceLibrary.Validate/Link/Issues, Store.VerifyFile, SHA-256 | IMPLEMENTED, проверены срок, версия, изменение байтов и область |
| Категорирование | Workflow.SuggestedCategory, CategorizationRules.Issues, SectorCategorization.Floor, IndicatorCalculations.Calculate/Validate | PARTIAL. Автоматические числовые правила, экспертные ответы и восемь отраслевых актов. Полнота специальных случаев требует эксперта |
| Модель угроз | ThreatBuilder.Generate, типы компонентов, последствия, связи каталога БДУ, сохранённые сценарии | IMPLEMENTED как построение кандидатов. Актуальность и обоснование вводит специалист |
| Меры и средства защиты | RemediationAdvice, SecuritySolutionEligibility.Check/IsCertificateCurrent | PARTIAL. Выбор по поддерживаемым свойствам и датированному реестру. Юридическая пригодность конкретной поставки требует проверки |
| План устранения | Workflow.CreateRemediationTasks/UpdateRemediationTasks, ключ оценки и меры | IMPLEMENTED. Создание и обновление открытой задачи — разные действия |
| Выпуск документов | RegulatoryDocuments.Build, WorkIssues.Populate, DocumentWriter.Docx/Ods, SubmissionPackage.Write | IMPLEMENTED в проверенных шаблонах. Черновик, замечания, выпуск и регистрация событий |
| Локальные роли, файлы и архив | LocalAccounts, Store.SaveManyAndSettings, Transfer.Backup/Restore | IMPLEMENTED для сценариев ролей, изоляции и восстановления. Защита от администратора ОС не проверялась |
| Офлайн-чтение нормативной библиотеки | NormativeLibrary.VerifiedSnapshot, источники и страницы | IMPLEMENTED после исправления. На baseline часть HTML отклонялась. Все 63 файловых источника совпали с сохранёнными SHA-256 |
| Работа без сервера | WPF, SQLite Windows и локальные ресурсы | IMPLEMENTED. Переносимый EXE загрузил комплектный coreclr 11.0.0 и открыл отдельную базу. [Запуск](evidence/net11-portable-startup.json) |
| Автоматическая отправка регулятору, криптографическая подпись | Регистрация событий согласования/подписания/отправки | NOT_IMPLEMENTED как сетевой обмен или сервис электронной подписи |
| Непрерывное обновление НПА и сертификатов | Датированные пакеты, скрипты tools | NOT_IMPLEMENTED в работающем приложении |
| Доказанная экономия рабочего времени | Необходимы сопоставимые наблюдения за специалистами | NOT_VERIFIED |

Основные точки входа для аудита находятся в [Core](../../Kii.Desktop/Core), [UI](../../Kii.Desktop/UI), [предметных](../../Kii.Tests) и [интерфейсных испытаниях](../../Kii.UiTests/Program.cs).
