# Talabat Backend

The backend component of the Talabat food ordering and delivery platform. It provides RESTful APIs for user authentication, restaurant and menu management, shopping carts, checkout, order processing, reviews, and administration.

## Table of Contents

- [Technology Stack](#technology-stack)
- [Features](#features)
- [Project Structure](#project-structure)
- [NuGet Packages](#nuget-packages)
- [Database Design](#database-design)
- [Prerequisites](#prerequisites)
- [Configuration](#configuration)
- [Getting Started](#getting-started)
- [API Endpoints](#api-endpoints)
- [Authentication and Authorization](#authentication-and-authorization)
- [Frontend Integration](#frontend-integration)
- [Notes](#notes)

## Technology Stack

| Technology | Purpose |
|---|---|
| C# | Backend programming language |
| .NET 10 / ASP.NET Core Web API | API framework |
| Entity Framework Core 10 | Object-relational mapping and database access |
| PostgreSQL | Relational database |
| Npgsql | PostgreSQL provider for Entity Framework Core |
| JWT Bearer Authentication | Token-based authentication and authorization |
| OpenAPI | API specification in Development |

## Features

### Authentication and User Management
- User registration and login.
- Password hashing using ASP.NET Core's `PasswordHasher<User>`.
- JWT generation and validation.
- Retrieve the currently authenticated user's information.
- Update profile information and change password.
- Admin endpoints to list users and promote a user to `RestaurantOwner`.

### Restaurant Management
- Browse and search restaurants.
- Filter restaurants by cuisine category and active status.
- Restaurant owners can create, update, and deactivate their restaurants.
- Administrators can manage restaurants and assign restaurant owners.

### Menu Management
- Retrieve restaurant menu items.
- Search menu items by title and filter by price or availability.
- Restaurant owners can create, update, and delete menu items.

### Cart and Checkout
- View the authenticated customer's cart.
- Add menu items, update quantities, remove items, and clear the cart.
- A cart is associated with one restaurant at a time.
- Checkout validates the cart and item availability, creates an order, and clears the cart.
- Cash on Delivery is the payment method accepted by the checkout request.

### Order Management
- Customers can create orders, view their order history, and cancel pending orders.
- Restaurant owners can view orders for their restaurants and update order statuses.
- Supported order statuses: `Pending`, `Preparing`, `OutForDelivery`, `Delivered`, and `Cancelled`.

### Reviews
- View restaurant reviews.
- Customers can create a review for an eligible delivered order.
- Customers can edit or delete their own reviews.
- A delivered order can be reviewed once while it has no existing review.

### Administration
- Admin dashboard summary with revenue from delivered orders, order counts, user count, monthly delivered-order revenue, and recent orders.
- User and restaurant administration.

## Project Structure

```text
Web-Development-Project-Backend-2026/
├── Talabat.API/
│   ├── Controllers/
│   │   ├── AdminController.cs
│   │   ├── AuthController.cs
│   │   ├── CartController.cs
│   │   ├── CheckoutController.cs
│   │   ├── MenuItemsController.cs
│   │   ├── OrderController.cs
│   │   ├── RestaurantsController.cs
│   │   ├── ReviewsController.cs
│   │   └── UserController.cs
│   ├── Data/
│   │   └── TalabatDbContext.cs
│   ├── DTOs/
│   ├── Migrations/
│   ├── Models/
│   ├── Services/
│   ├── Properties/
│   ├── Program.cs
│   ├── Talabat.API.csproj
│   ├── appsettings.json
│   └── appsettings.Development.json
├── Web-Development-Project-Backend-2026.sln
└── .gitignore
```

- **Controllers:** Define HTTP routes and handle incoming API requests.
- **DTOs:** Define the data transferred between the API and its clients.
- **Models:** Represent the application's database entities.
- **Data:** Contains `TalabatDbContext`, the Entity Framework Core database context and relationship configuration.
- **Services:** Contains authentication, JWT, checkout, and order business logic.
- **Migrations:** Contains the Entity Framework Core database migration history.

## NuGet Packages

The project file (`Talabat.API.csproj`) specifies the following packages:

| Package | Version | Purpose |
|---|---:|---|
| `Microsoft.AspNetCore.Authentication.JwtBearer` | 10.0.7 | JWT Bearer authentication |
| `Microsoft.AspNetCore.OpenApi` | 10.0.7 | OpenAPI document generation |
| `Microsoft.EntityFrameworkCore.Design` | 10.0.15 | Entity Framework Core design-time and migration support |
| `Microsoft.OpenApi` | 2.7.5 | OpenAPI document model |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | PostgreSQL provider for Entity Framework Core |

## Database Design

The application uses PostgreSQL through Entity Framework Core. The database context is `TalabatDbContext`.

### Entities

| Entity | Description |
|---|---|
| `User` | Stores customer, restaurant owner, and administrator account information |
| `Restaurant` | Stores restaurant details and its owner |
| `MenuItem` | Stores items belonging to a restaurant |
| `Cart` | Stores a customer's active cart and associated restaurant |
| `CartItem` | Stores menu items and quantities in a cart |
| `Order` | Stores customer orders, delivery details, payment method, status, and total |
| `OrderItem` | Stores the menu items and unit prices included in an order |
| `Review` | Stores a customer's review associated with a restaurant and order |

### Main Relationships

- A user can own multiple restaurants.
- A user can place multiple orders.
- A restaurant has multiple menu items.
- A restaurant can have multiple orders and reviews.
- An order belongs to one customer and one restaurant.
- An order contains multiple order items.
- Each order item references a menu item.
- A customer has one cart; a cart belongs to one restaurant and contains cart items.
- A review belongs to a customer, a restaurant, and one order. The order-review relationship is one-to-one.

Primary keys are represented by the entity ID properties (for example, `UserId`, `RestaurantId`, and `OrderId`). Foreign keys are represented by properties such as `OwnerId`, `CustomerId`, `RestaurantId`, `OrderId`, and `MenuItemId`.

The complete ERD, including all attributes, primary keys, foreign keys, and cardinalities, should be provided as a separate project documentation deliverable.

## Prerequisites

Install the following before running the backend:

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [PostgreSQL](https://www.postgresql.org/download/)
- A code editor such as Visual Studio or Visual Studio Code
- The Entity Framework Core command-line tool (`dotnet-ef`) for applying migrations

## Configuration

The API reads its database connection string and JWT signing key from configuration.

The checked-in `appsettings.json` contains the JWT issuer and audience:

- `Jwt:Issuer`: `Talabat.API`
- `Jwt:Audience`: `Talabat.Client`

It intentionally does not contain the database connection string or JWT signing key. Configure these values locally using .NET User Secrets rather than committing credentials to source control.

Open a terminal in the `Talabat.API` directory and run:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=talabat_db;Username=YOUR_POSTGRES_USERNAME;Password=YOUR_POSTGRES_PASSWORD"
dotnet user-secrets set "Jwt:Key" "REPLACE_WITH_A_LONG_RANDOM_SECRET_KEY"
```

Replace the PostgreSQL username and password with your local PostgreSQL credentials. Use a strong, private JWT key; do not publish it or commit it to the repository.

The project already has a `UserSecretsId` in its `.csproj`, so `dotnet user-secrets init` is not required for this project.

> The database name `talabat_db` is the name used in the team's development setup. If your local database has a different name, use that name in the connection string.

## Getting Started

### 1. Clone the repository

```bash
git clone https://github.com/June-6-cpu/Web-Development-Project-Backend-2026.git
cd Web-Development-Project-Backend-2026
```

If the required implementation is on the team's review branch, check out that branch before continuing:

```bash
git checkout my_review
```

Use the actual shared branch name if it changes. The uploaded source snapshot used for this README identified its local branch as `my-reviews`.

### 2. Restore dependencies

From the repository root:

```bash
dotnet restore
```

### 3. Create the PostgreSQL database

Create a PostgreSQL database matching the database name in your `DefaultConnection` connection string (the development database name is `talabat_db`).

### 4. Configure User Secrets

From the `Talabat.API` directory, set the connection string and JWT key as described in [Configuration](#configuration).

### 5. Install the EF Core command-line tool

If `dotnet-ef` is not already installed:

```bash
dotnet tool install --global dotnet-ef --version 10.0.15
```

If it is already installed, update it if needed:

```bash
dotnet tool update --global dotnet-ef --version 10.0.15
```

### 6. Apply database migrations

From the `Talabat.API` directory:

```bash
dotnet ef database update
```

This applies the migrations included in the project to the configured PostgreSQL database.

### 7. Run the API

From the `Talabat.API` directory:

```bash
dotnet run
```

The HTTP launch profile is configured for:

```text
http://localhost:5151
```

The HTTPS launch profile is configured for:

```text
https://localhost:7204
http://localhost:5151
```

In Development, the OpenAPI document is mapped at:

```text
/openapi/v1.json
```

For example: `http://localhost:5151/openapi/v1.json`.

## API Endpoints

All routes below are relative to the API base URL, for example `http://localhost:5151`.

`Public` means no JWT is required. Other access requirements are listed in the Authorization column. Protected endpoints expect a Bearer token in the `Authorization` header.

### Authentication

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/auth/register` | Public | Register a customer account |
| `POST` | `/api/auth/login` | Public | Authenticate and receive a JWT |
| `GET` | `/api/auth/me` | Authenticated user | Get the current user's information |

### Users

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/users` | Admin | List non-admin users |
| `PUT` | `/api/users/{id}/make-owner` | Admin | Promote a user to `RestaurantOwner` |
| `PUT` | `/api/users/me` | Authenticated user | Update the current user's profile |
| `PUT` | `/api/users/me/password` | Authenticated user | Change the current user's password |

### Restaurants

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/restaurants` | Public | List restaurants; supports `search`, `cuisineCategory`, and `isActive` query filters |
| `GET` | `/api/restaurants/{id}` | Public | Get restaurant details |
| `GET` | `/api/restaurants/my-restaurants` | RestaurantOwner or Admin | List restaurants managed by the current owner; Admin can list all |
| `POST` | `/api/restaurants` | RestaurantOwner or Admin | Create a restaurant |
| `PUT` | `/api/restaurants/{id}` | RestaurantOwner or Admin (owner checks apply) | Update a restaurant |
| `DELETE` | `/api/restaurants/{id}` | RestaurantOwner or Admin (owner checks apply) | Deactivate a restaurant |
| `PUT` | `/api/restaurants/{id}/owner/{ownerId}` | Admin | Assign a restaurant owner |

### Menu Items

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/restaurants/{restaurantId}/menu-items` | Public | List a restaurant's menu items; supports `search`, `minPrice`, `maxPrice`, and `isAvailable` filters |
| `GET` | `/api/menuitems/{id}` | Public | Get a menu item |
| `POST` | `/api/restaurants/{restaurantId}/menu-items` | RestaurantOwner (ownership check applies) | Create a menu item |
| `PUT` | `/api/menuitems/{id}` | RestaurantOwner (ownership check applies) | Update a menu item |
| `DELETE` | `/api/menuitems/{id}` | RestaurantOwner (ownership check applies) | Delete a menu item |

### Cart

All cart endpoints require the `Customer` role.

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/cart` | Customer | Get the current customer's cart |
| `POST` | `/api/cart/items` | Customer | Add an item to the cart |
| `PUT` | `/api/cart/items/{menuItemId}` | Customer | Update an item's quantity |
| `DELETE` | `/api/cart/items/{menuItemId}` | Customer | Remove an item from the cart |
| `DELETE` | `/api/cart` | Customer | Clear the cart |

### Checkout

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/checkout` | Customer | Validate the cart and submit checkout |

The checkout request includes a delivery address, Egyptian mobile number, optional notes, and payment method. The implemented checkout DTO currently accepts `CashOnDelivery`.

### Orders

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `POST` | `/api/orders` | Customer | Create an order |
| `GET` | `/api/orders/my-orders` | Customer | Get the current customer's orders |
| `PUT` | `/api/orders/{id}/cancel` | Customer | Cancel a pending order belonging to the current customer |
| `GET` | `/api/orders/restaurant/{restaurantId}` | RestaurantOwner | Get orders for the owner's restaurant |
| `PUT` | `/api/orders/{id}/status` | RestaurantOwner | Update an order's status, subject to ownership and status-transition checks |

### Reviews

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/restaurants/{restaurantId}/reviews` | Public | List reviews for a restaurant |
| `POST` | `/api/restaurants/{restaurantId}/reviews` | Authenticated user | Create a review for an eligible delivered order |
| `PUT` | `/api/restaurants/{restaurantId}/reviews/{reviewId}` | Authenticated review owner | Update the user's own review |
| `DELETE` | `/api/restaurants/{restaurantId}/reviews/{reviewId}` | Authenticated review owner | Delete the user's own review |

Review ratings must be between 1 and 5, and a comment is required. The API checks that the customer has a delivered order for the restaurant that has not already been reviewed.

### Administration

| Method | Endpoint | Access | Description |
|---|---|---|---|
| `GET` | `/api/admin/dashboard` | Admin | Get dashboard statistics and recent orders |

## Authentication and Authorization

The API uses JWT Bearer authentication.

1. Register using `POST /api/auth/register`, or log in using `POST /api/auth/login`.
2. The login response provides a JWT.
3. Include the token when calling protected endpoints:

```http
Authorization: Bearer YOUR_JWT_TOKEN
```

The token contains the user's identifier, name, email, and role. Tokens are configured to expire after one hour.

### Roles

| Role | Description |
|---|---|
| `Customer` | Default role assigned during registration; can manage a cart, checkout, and manage personal orders |
| `RestaurantOwner` | Can manage owned restaurants and menu items and process restaurant orders |
| `Admin` | Can access administration endpoints, manage restaurants, and assign restaurant owners |

The role is enforced by authorization attributes on protected controllers and actions. Restaurant ownership is also checked for applicable management operations.

## Frontend Integration

The backend is configured with a CORS policy named `ReactFrontend`, allowing the local Vite development origin:

```text
http://localhost:5173
```

If the frontend runs on a different origin, update the `ReactFrontend` CORS policy in `Program.cs` to include that origin.

The frontend should:
- Send JSON request bodies using the DTO structure expected by each endpoint.
- Store the login token according to the frontend's authentication implementation.
- Send the JWT as a Bearer token for protected API requests.
- Handle HTTP response codes such as `400`, `401`, `403`, `404`, and `409` where applicable.

## Notes

- Do not commit database credentials, JWT signing keys, or other secrets.
- The application maps the OpenAPI document in the Development environment; it does not configure a Swagger UI in the current `Program.cs`.
- **Checkout service registration:** The uploaded source snapshot contains `CheckoutController` and `CheckoutService`, but `Program.cs` does not currently register `CheckoutService` in dependency injection. Before using `POST /api/checkout`, register it in `Program.cs` alongside the other services:

  ```csharp
  builder.Services.AddScoped<CheckoutService>();
  ```

  Also ensure `using Talabat.API.Services;` is present (it is present in the supplied `Program.cs`).
- The README documents the uploaded backend source snapshot. If the shared branch is updated, review the endpoints, package versions, and setup instructions against that updated code before publishing.
