![Build status](https://github.com/ryanwebjackson/BookmarkAnalyzer/actions/workflows/deploy.yml/badge.svg)

# BookmarkAnalyzer

The goal of this project is to pull in browser bookmark data, analyze it various ways, and send results back to a user in a convenient manner.  

The vision is to use bookmarks more effectively, and glean insights from my own web use.

## Cookies and consent

The web app uses cookies only for consent, session state, and the upload form's antiforgery token. It does not configure analytics, advertising, or tracking cookies.

| Cookie | When it is used | Purpose and lifetime |
| --- | --- | --- |
| `.AspNet.Consent` | Set when a visitor selects **Accept** in the cookie notice. | Records consent so the app can allow non-essential cookies. The consent cookie lasts about one year. It is written by browser JavaScript, so it is not `HttpOnly`. |
| `.AspNetCore.Session` | Set when a visitor who has consented uploads a bookmark file. | Associates the browser with its latest in-memory analysis. It is non-essential and is not set before consent. It is `HttpOnly`, has `SameSite=Lax`, and is a session cookie (no persistent browser expiry). The server-side session expires after 20 minutes of inactivity by default; analysis data is cached for up to 30 minutes. |
| `.AspNetCore.Antiforgery.*` | Set when the upload form is rendered. | ASP.NET Core's antiforgery cookie, paired with a hidden token in the form. It is `HttpOnly` and `SameSite=Strict`. The upload action validates the cookie and form token on every POST; missing or invalid tokens are rejected before processing. |

### SameSite policy

The app applies `SameSite=Lax` as its minimum cookie policy. This replaced `SameSite=None` because the consent banner is also tested over plain HTTP: browsers reject `SameSite=None` cookies unless they also have the `Secure` attribute, and the consent cookie is created in JavaScript. `Lax` allows the consent and session cookies to work for this app's first-party page requests without requiring a cross-site cookie.

`Lax` is a tradeoff, not a complete CSRF defense. Browsers generally withhold these cookies on cross-site subresource requests and cross-site POSTs, but may send them on top-level cross-site safe navigations. `SameSite=Strict` would restrict cross-site sending further but can disrupt legitimate navigation from external sites; `SameSite=None` permits cross-site use and requires `Secure` over HTTPS. SameSite settings do not replace explicit antiforgery validation on state-changing endpoints.

## Dependency rationale and tradeoffs

### IIS deployment action

The deployment workflow uses [`rasmusbuchholdt/simply-web-deploy`](https://github.com/rasmusbuchholdt/simply-web-deploy) to publish the web app to IIS through Microsoft Web Deploy. It is a small composite action that wraps `msdeploy` and manages stopping and starting the IIS application pool, avoiding a custom deployment implementation in this repository.

The tradeoff is that a third-party action runs with access to the deployment credentials. The action is small and its scripts are inspectable, but its release tag is not an immutable reference. Pin third-party actions to a reviewed full commit SHA where practical, and keep the deployment job restricted to trusted pushes and least-privilege credentials.

The action's deployment script passes `-allowUntrusted`, which disables certificate validation for the Web Deploy connection. Prefer a valid, trusted server certificate and avoid this option where possible. Also, the action starts the application pool in a later step; if deployment fails, that step may be skipped and the pool may remain stopped. A repository-owned deployment script would reduce reliance on third-party action code and could guarantee pool cleanup, but would add maintenance responsibility. See the [deployment workflow](.github/workflows/deploy.yml) and the action's [deployment script](https://github.com/rasmusbuchholdt/simply-web-deploy/blob/2.1.0/Scripts/Deploy-ApplicationPackage.ps1).
