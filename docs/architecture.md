# How the code is organized

The project follows clean architecture. Each part may only use the parts above it in this table, except that Web also uses Infrastructure to start everything up.

| Project | What is inside |
| --- | --- |
| `src/NileSpice.Domain` | The rules of the restaurant: dishes, courses, prices, phone numbers, opening hours, tables and rooms, bookings, what counts as an activity |
| `src/NileSpice.Application` | Everything people can do, one small class per action |
| `src/NileSpice.Infrastructure` | The database, Identity accounts, Google, email, photo files, the activity history |
| `src/NileSpice.Web` | Pages, forms, both languages, booking tickets and the log files |
| `tests` | Automatic tests |

## Design patterns

| Design pattern | Where | Why |
| --- | --- | --- |
| CQRS | `Application` | Actions that change data are separate from ones that only read |
| Mediator | `Sender` | Controllers send a request without knowing who handles it |
| Chain of responsibility | `Application/Messaging` | Every request is logged, checked for permission, checked for mistakes, then added to the activity history |
| Repository, Unit of work | `DishRepository`, `CourseRepository`, `RatingRepository`, `BookingRepository`, `AppDbContext` | Rules don't depend on the database |
| Adapter | `UserAccounts`, `ExternalLogins`, `PhotoStore` | The rest of the app never touches Identity or photo files directly |
| Decorator | `EditableLocalizer` | Texts the staff changed go on top of the ones the site came with |
| Strategy | `TextFormat`, `IEmailSender` | Swap how text is written or email is sent |
| Factory | `Dish.Create`, `Course.Create`, `TextFormatFactory` | An invalid dish or course can't exist; the right language is picked in one place |
| Value object | `LocalizedText` | English and Arabic text always travel together |
| Result | `Result` | Expected problems are returned, not thrown |
| Options | `SiteOptions`, `EmailOptions`, `ActivityOptions`, `PhotoOptions` | Settings are typed and checked |
