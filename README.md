![Build status](https://github.com/ryanwebjackson/BookmarkAnalyzer/actions/workflows/deploy.yml/badge.svg)

# BookmarkAnalyzer

The goal of this project is to pull in browser bookmark data, analyze it various ways, and send results back to a user in a convenient manner.  

The vision is to use bookmarks more effectively, and glean insights from my own web use.

## Bookmark upload storage

The web app uses the in-memory upload store by default. To store uploads in SQL Server, set `BookmarkStore:Provider` to `SqlServer` and configure the `ConnectionStrings:BookmarkStore` connection string outside source control. For example, with ASP.NET Core environment variables:

```text
BookmarkStore__Provider=SqlServer
ConnectionStrings__BookmarkStore=Server=tcp:<host>,<port>;Database=<database>;User ID=<user>;Password=<password>;Encrypt=True;TrustServerCertificate=False;
```

In GitHub Actions, set the provider with the repository variable `BOOKMARK_STORE_PROVIDER=SqlServer` and add the connection string as the `BOOKMARK_STORE_CONNECTION_STRING` repository secret. Leaving the provider variable unset selects `InMemory`; the deployment workflow does not add a connection string in that mode.

Before enabling SQL Server storage, run `Bookmarks.DataPersistence/Scripts/CreateBookmarkUploadData.sql` against the target database. The application does not create or migrate database objects automatically. Grant the application's database user only the required `SELECT`, `INSERT`, `UPDATE`, and `DELETE` permissions on `dbo.BookmarkUploadData`; create the table using an administrator account. SQL-backed upload data becomes unavailable after 30 minutes, matching the in-memory store's lifetime, and expired rows are purged during subsequent reads or writes.

## Authentication

The web app uses ASP.NET Core Identity with local email-and-password accounts and optionally Google sign-in. Visitors can register directly; local registration signs them in immediately and does not require email confirmation. Passwords must be at least 12 characters and include an uppercase letter, lowercase letter, digit, and non-alphanumeric character. Five failed local sign-in attempts lock an account for 15 minutes. Password reset is not available because the app does not configure an email sender.

To enable Google sign-in, create an OAuth client in Google Cloud Console and configure `Authentication:Google:ClientId` and `Authentication:Google:ClientSecret` (for example, `Authentication__Google__ClientId` and `Authentication__Google__ClientSecret` environment variables). For the GitHub Actions IIS deployment, add the client ID and secret as repository secrets named `GOOGLE_AUTH_CLIENT_ID` and `GOOGLE_AUTH_CLIENT_SECRET`. Register the app's `/signin-google` callback URL with Google using the deployed HTTPS origin. Both settings must be provided; if neither is set, local sign-in remains available without the Google option. Google account creation requires a verified email; an existing local account is not automatically linked.

Identity accounts and external login links are stored in SQLite at `BookmarkImportClient.Web/App_Data/bookmark-auth.db` by default. The Identity schema is created automatically at startup. Set `Authentication:DatabasePath` to a persistent, writable path outside the deployed application directory when needed, for example `Authentication__DatabasePath=/var/lib/bookmark-analyzer/bookmark-auth.db`. Data-protection keys used to validate sign-in cookies are stored beside the database under `DataProtection-Keys`; set `Authentication:DataProtectionKeysPath` to another persistent path if needed. Restrict write access to both locations and protect their contents at rest. Back up the database and keys independently of bookmark upload data.

All application pages and operations require a signed-in account except the sign-in, registration, privacy, and error pages. The authentication cookie is essential, `HttpOnly`, `SameSite=Lax`, secure-only, and has a 12-hour sliding expiration. Upload data remains associated with the browser session and expires after 30 minutes; it is not retained as a per-account bookmark library.

## Cookies and consent

The web app uses cookies for authentication, consent, session state, and the upload form's antiforgery token. It does not configure analytics, advertising, or tracking cookies.

| Cookie | When it is used | Purpose and lifetime |
| --- | --- | --- |
| `.AspNet.Consent` | Set when a visitor selects **Accept** in the cookie notice. | Records consent so the app can allow non-essential cookies. The consent cookie lasts about one year. It is written by browser JavaScript, so it is not `HttpOnly`. |
| `.BookmarkAnalyzer.Auth` | Set when a visitor registers or signs in. | Carries the signed-in account ticket. It is essential, `HttpOnly`, secure-only, and `SameSite=Lax`. The browser cookie is a session cookie; the server-side ticket expires after 12 hours of inactivity, with sliding expiration. |
| `.AspNetCore.Session` | Set when a visitor who has consented uploads a bookmark file. | Associates the browser with its latest analysis. It is non-essential and is not set before consent. It is `HttpOnly`, has `SameSite=Lax`, and is a session cookie (no persistent browser expiry). The server-side session expires after 20 minutes of inactivity by default; upload data expires after 30 minutes in the configured store. |
| `.AspNetCore.Antiforgery.*` | Set when a form requiring validation is rendered. | ASP.NET Core's antiforgery cookie, paired with a hidden token in the form. It is `HttpOnly` and `SameSite=Strict`. State-changing account and upload actions validate the cookie and form token; missing or invalid tokens are rejected before processing. |

### SameSite policy

The app applies `SameSite=Lax` as its minimum cookie policy. This replaced `SameSite=None` because the consent banner is also tested over plain HTTP: browsers reject `SameSite=None` cookies unless they also have the `Secure` attribute, and the consent cookie is created in JavaScript. `Lax` allows the consent and session cookies to work for this app's first-party page requests without requiring a cross-site cookie.

`Lax` is a tradeoff, not a complete CSRF defense. Browsers generally withhold these cookies on cross-site subresource requests and cross-site POSTs, but may send them on top-level cross-site safe navigations. `SameSite=Strict` would restrict cross-site sending further but can disrupt legitimate navigation from external sites; `SameSite=None` permits cross-site use and requires `Secure` over HTTPS. SameSite settings do not replace explicit antiforgery validation on state-changing endpoints.

## Dependency rationale and tradeoffs

### Identity database and SQLite

ASP.NET Core Identity uses SQLite for account storage, with Entity Framework Core's SQLite provider. SQLite keeps setup self-contained without requiring a separately managed database server, and its database file survives application and server restarts when stored on durable disk. The default database and data-protection keys live under `BookmarkImportClient.Web/App_Data`; deployments that replace or use ephemeral application storage can lose the database or keys. Configure both paths to persistent, writable storage in production, restrict access to those files, and back them up. Losing only the data-protection keys invalidates existing sign-in cookies but does not delete accounts. SQLite is intended for a single app instance; deployments with multiple instances should use shared persistent storage or a centralized database.

### Google authentication provider

The web app uses Microsoft's ASP.NET Core Google authentication provider to integrate Google OAuth with Identity's external-login store. It is registered only when both OAuth credentials are configured, so local accounts continue to work without Google credentials. Keep the client secret in deployment secrets or an environment-variable provider, not in source control.

### IIS deployment action

The deployment workflow uses [`rasmusbuchholdt/simply-web-deploy`](https://github.com/rasmusbuchholdt/simply-web-deploy) to publish the web app to IIS through Microsoft Web Deploy. It is a small composite action that wraps `msdeploy` and manages stopping and starting the IIS application pool, avoiding a custom deployment implementation in this repository.

The tradeoff is that a third-party action runs with access to the deployment credentials. The action is small and its scripts are inspectable, but its release tag is not an immutable reference. Pin third-party actions to a reviewed full commit SHA where practical, and keep the deployment job restricted to trusted pushes and least-privilege credentials.

The action's deployment script passes `-allowUntrusted`, which disables certificate validation for the Web Deploy connection. Prefer a valid, trusted server certificate and avoid this option where possible. Also, the action starts the application pool in a later step; if deployment fails, that step may be skipped and the pool may remain stopped. A repository-owned deployment script would reduce reliance on third-party action code and could guarantee pool cleanup, but would add maintenance responsibility. See the [deployment workflow](.github/workflows/deploy.yml) and the action's [deployment script](https://github.com/rasmusbuchholdt/simply-web-deploy/blob/2.1.0/Scripts/Deploy-ApplicationPackage.ps1).
