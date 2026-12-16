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

## Cookies and consent

The web app uses cookies only for consent, session state, and the upload form's antiforgery token. It does not configure analytics, advertising, or tracking cookies.

| Cookie | When it is used | Purpose and lifetime |
| --- | --- | --- |
| `.AspNet.Consent` | Set when a visitor selects **Accept** in the cookie notice. | Records consent so the app can allow non-essential cookies. The consent cookie lasts about one year. It is written by browser JavaScript, so it is not `HttpOnly`. |
| `.AspNetCore.Session` | Set when a visitor who has consented uploads a bookmark file. | Associates the browser with its latest analysis. It is non-essential and is not set before consent. It is `HttpOnly`, has `SameSite=Lax`, and is a session cookie (no persistent browser expiry). The server-side session expires after 20 minutes of inactivity by default; upload data expires after 30 minutes in the configured store. |
| `.AspNetCore.Antiforgery.*` | Set when the upload form is rendered. | ASP.NET Core's antiforgery cookie, paired with a hidden token in the form. It is `HttpOnly` and `SameSite=Strict`. The upload action validates the cookie and form token on every POST; missing or invalid tokens are rejected before processing. |

### SameSite policy

The app applies `SameSite=Lax` as its minimum cookie policy. This replaced `SameSite=None` because the consent banner is also tested over plain HTTP: browsers reject `SameSite=None` cookies unless they also have the `Secure` attribute, and the consent cookie is created in JavaScript. `Lax` allows the consent and session cookies to work for this app's first-party page requests without requiring a cross-site cookie.

`Lax` is a tradeoff, not a complete CSRF defense. Browsers generally withhold these cookies on cross-site subresource requests and cross-site POSTs, but may send them on top-level cross-site safe navigations. `SameSite=Strict` would restrict cross-site sending further but can disrupt legitimate navigation from external sites; `SameSite=None` permits cross-site use and requires `Secure` over HTTPS. SameSite settings do not replace explicit antiforgery validation on state-changing endpoints.

## Dependency rationale and tradeoffs

### IIS deployment action

The deployment workflow uses [`rasmusbuchholdt/simply-web-deploy`](https://github.com/rasmusbuchholdt/simply-web-deploy) to publish the web app to IIS through Microsoft Web Deploy. It is a small composite action that wraps `msdeploy` and manages stopping and starting the IIS application pool, avoiding a custom deployment implementation in this repository.

The tradeoff is that a third-party action runs with access to the deployment credentials. The action is small and its scripts are inspectable, but its release tag is not an immutable reference. Pin third-party actions to a reviewed full commit SHA where practical, and keep the deployment job restricted to trusted pushes and least-privilege credentials.

The action's deployment script passes `-allowUntrusted`, which disables certificate validation for the Web Deploy connection. Prefer a valid, trusted server certificate and avoid this option where possible. Also, the action starts the application pool in a later step; if deployment fails, that step may be skipped and the pool may remain stopped. A repository-owned deployment script would reduce reliance on third-party action code and could guarantee pool cleanup, but would add maintenance responsibility. See the [deployment workflow](.github/workflows/deploy.yml) and the action's [deployment script](https://github.com/rasmusbuchholdt/simply-web-deploy/blob/2.1.0/Scripts/Deploy-ApplicationPackage.ps1).
