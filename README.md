# PickleHub

PickleHub is a web-based pickleball court reservation system. Players can check court availability and book one-hour slots online, while administrators manage reservations, payments, schedules, and court rates.

## Features

**Players**
- Create an account and log in
- View available, reserved, blocked, and past slots for each court
- Book a one-hour slot up to 30 days ahead
- Choose Cash, GCash, or Maya as the payment method
- View their reservations and cancel upcoming ones with a reason
- Update their profile and change their password

**Administrators**
- View and filter reservations by court, date, or payment status
- Cancel upcoming reservations with a reason
- Mark reservations as Paid or Unpaid
- Block and unblock time slots (for example, for maintenance)
- Change court hourly rates without affecting existing bookings
- View reports on bookings, collections, payment methods, and busiest hours

## Tech Stack

| Part | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core (.NET 10) Minimal APIs |
| Database | SQLite with Entity Framework Core |
| Frontend | HTML, CSS, JavaScript |
| Authentication | Cookie-based login with Player and Admin roles |

## Getting Started

### Requirements
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Git](https://git-scm.com/)

### Run the app

```bash
git clone https://github.com/Reccan5259/PickleHub.git
cd PickleHub
dotnet run
```

Then open http://localhost:5080 in your browser. The database (`picklehub.db`) and sample data are created automatically on the first run.

### Sample accounts

| Role | Email | Password |
| --- | --- | --- |
| Admin | `admin@example.test` | `Pickle123` |
| Player | `player@example.test` | `Pickle123` |

> These accounts are for local testing only. Change the passwords before deploying the app.

To reset the data, stop the app, delete `picklehub.db`, and run the app again.

## Booking Rules

- Courts are open from 7:00 AM to 9:00 PM, Philippine time.
- Each reservation is for one court for one hour.
- Past, reserved, and blocked slots cannot be booked.
- GCash and Maya bookings require a reference number.
- New bookings start as Unpaid until an administrator verifies the payment. PickleHub records payments but does not process them.

## Security

- Passwords are stored as salted PBKDF2-SHA256 hashes.
- Login cookies are HttpOnly and SameSite=Strict.
- Dashboard pages and API endpoints are protected by role on the server.
- Input is validated on the server.
- A unique database index prevents double booking.

## Project Structure

```text
PickleHub/
├── Data/               Database context and sample data
├── Endpoints/          API endpoints
├── Models/             Database entities and request types
├── Services/           Booking rules, validation, password hashing
├── wwwroot/            HTML, CSS, and JavaScript
├── Program.cs          App startup and configuration
└── appsettings.json    App settings
```
