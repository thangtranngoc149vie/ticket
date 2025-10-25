# CRM Ticket Processing APIs

This repository contains a .NET 8 Web API that implements the CRM "Ticket Processing" endpoints described in the product specification.

## Projects

| Project | Description |
|---------|-------------|
| `Ticket.Api` | ASP.NET Core Web API that exposes ticket, comment, attachment, tag, and workflow endpoints. |

## Getting started

1. **Configure PostgreSQL access** – the API expects a PostgreSQL instance. Update `Ticket.Api/appsettings.json` (and/or environment variables) with your connection string.
2. **Restore & build**:

   ```bash
   dotnet build
   ```

3. **Run the API**:

   ```bash
   dotnet run --project Ticket.Api
   ```

4. **Authenticate requests** – the development authentication handler accepts a bearer token with debug metadata, e.g.

   ```http
   Authorization: Bearer user_id=00000000-0000-0000-0000-000000000001;org_id=00000000-0000-0000-0000-0000000000ab;perms=crm:ticket:read,crm:ticket:update,crm:ticket:comment,crm:ticket:attach,crm:ticket:tag,crm:ticket:pause,crm:ticket:resume,crm:ticket:close,crm:ticket:view_internal_note,crm:workflow:control
   ```

Swagger UI is available in development at `/swagger`.
