# MaxMind minFraud plugin for Hostpanel

Screens orders with the MaxMind minFraud Score or Insights web service and records an **approve**, **review** or
**reject** verdict per invoice. Built on the public `Hostpanel.Sdk` as a standalone plugin; it is not part of the host.
Tracks innovayse/hostpanel#1125. It implements the fraud-scoring contract (`IFraudScoringPlugin`, capability
`fraudScoring`), which **requires the next SDK release** (see [Host requirement](#host-requirement)).

Operator documentation, including the personal data sent to MaxMind: [docs/operator.md](docs/operator.md).

## Layout

| Path | What |
|---|---|
| `src/Innovayse.Plugins.MinFraud/plugin.json` | Manifest v2: settings, admin routes, the `admin.client.panels` slot, locales |
| `src/.../views/screenings.json` | The admin panel view: connection test action and the verdict table |
| `src/.../Settings/` | Reading and checking the saved settings (fails closed on any invalid value) |
| `src/.../Screening/` | Domain: order data, verdict policy, screen-once store records, `OrderScreener` |
| `src/.../Vendor/` | minFraud port (`IMinFraudClient`), HTTP adapter, request writer, answer reader |
| `src/.../MinFraudPlugin.cs` | Entry point (`IPluginEndpoints`, `IPluginStatus`, `IFraudScoringPlugin`) |
| `tests/Innovayse.Plugins.MinFraud.Tests/` | xUnit tests; vendor tests run against a loopback `StubHttpServer` with documented bodies |

## Behaviour

- **Verdict.** `risk_score >= rejectThreshold` rejects, `>= reviewThreshold` holds for review, otherwise approves. A
  custom rule on the MaxMind account (`disposition.action`) can only make the verdict stricter (`reject`,
  `manual_review`); `accept` and `test` never loosen the score's verdict. An unknown action is treated as manual review.
- **Screen once.** The verdict is stored per invoice (`minfraud.verdict.{invoiceId}` in the client's plugin store).
  A stored verdict is returned without a new lookup, so a retry never bills twice. A claim key
  (`IPluginStoreAdvanced.SetIfAbsentAsync`, 5 minute lifetime) stops two processes screening the same order at once.
- **Fail closed.** Unreachable vendor, timeout (10 s send, 10 s read), 4xx/5xx, a redirect, an oversized or malformed
  answer, or an unreadable stored record all give **review**, never approve. The failure is stored, so it is not looked
  up again; an administrator decides. Unusable settings screen nothing and store nothing (HTTP 409 `settings_invalid`).
- **Pre-creation score is fail-open by contract.** `IFraudScoringPlugin.ScoreAsync` (registration and checkout) sends
  only the IP address, the e-mail domain and the billing country. Any failure (unusable settings, vendor error, timeout,
  host cancellation) answers no score (`null`), never a guess and never an exception, so the host's own signals decide
  alone. Only the admin invoice screening above is fail-closed (review).
- **Secrets.** The license key is a `secret` setting (stored by the host as a secret), lives only in
  `MinFraudSettings.LicenseKey` (`[SecretMember]`, prints `***`), is sent only as the basic-auth header to the address the
  request was built for (`PluginHttp.EnsureFinalHost`), and never appears in a log line, exception message or reply.
  Exceptions carry fixed messages and no inner exception.
- **Data minimisation.** Email is sent as an MD5 hash plus domain by default (`hashEmail`). Values that break a
  documented constraint are left out instead of sent.

## Admin routes

| Method | Path | What |
|---|---|---|
| GET | `/screenings` | Verdicts of the page client's invoices (at most the 50 newest the host lists) |
| POST | `/invoices/{invoiceId}/screen` | Screen one invoice of the page client, once |
| POST | `/connection/test` | One minimal lookup with the saved credentials (costs one query) |

## SDK gaps (blocking parts of #1125)

> Since this was written the SDK gained `IFraudScoringPlugin` (next SDK release), which this plugin implements: the host
> asks it for a score before a registration or an order is created and decides itself. The items below describe what
> the 3.18.0 contract lacked and what is still open beyond that score (holding an order in a review queue, an admin
> order slot).

The issue says to agree a contract in the issue and add it to the SDK in a separate change if no hook can hold an order.
SDK 3.18.0 has none, so these acceptance items **cannot be completed in this repository alone**:

1. **Hold an order for manual review instead of activating it.** `IFulfilmentPlugin.OnInvoicePaidAsync` is a
   notification after payment for digital lines only; it cannot stop activation. Proposed SDK contract (to agree on the
   issue): an optional `IOrderScreeningPlugin` with
   `Task<OrderScreeningDecision> ScreenOrderAsync(OrderScreeningContext context, CancellationToken ct)`, called by the
   host before it activates an order, where `OrderScreeningDecision` is `Approve | Review | Reject` plus score and a
   reason code, and a host rule that `Review` holds the order in the admin review queue (the host already has fraud
   settings and a fraud log). `OrderScreeningContext` needs the order id, client email, the order's IP address, the
   billing address (name, street, city, region, postal, country, phone), the amount and currency and, where the gateway
   gives them, the card IIN/last digits and payment processor.
2. **Order data.** `IPluginHostApi` shares no IP address and no billing address (`PluginClientProfile` has name, email,
   currency, language only). Until (1) exists, screening sends the email, amount and currency only; `ScreeningOrder` and
   the request writer already support IP and billing so the new hook only needs to fill them.
3. **Admin order view.** The SDK slot list (`PluginSlots` 1.0) has no admin order slot. The verdict and score are shown
   on the admin **client** page (`admin.client.panels`) per invoice instead. An `admin.order.panels` slot with
   `orderId`/`invoiceId` context would place it on the order view.

When the contract exists, `MinFraudPlugin` implements it by building a `ScreeningOrder` from the context and calling
the same `OrderScreener`; nothing in the domain or vendor layer changes.

## Not verified / open

- **Not built or run.** No restore, build or test was run when this was written. CI runs them; `TreatWarningsAsErrors`
  is on.
- **MD5 normalisation.** MaxMind documents that `email.address` may be an MD5 hash and `email.domain` is then needed,
  but this page gives no normalisation rule. This plugin hashes the trimmed, lower-cased address; MaxMind's official
  client libraries normalise further (for example some provider-specific aliases), which may improve matching.
- **Connection test cost.** There is no documented free credential check; the test sends one Score/Insights lookup
  with only the RFC 5737 documentation address `192.0.2.1`. Whether MaxMind bills it as a normal query is assumed.
- **Error bodies.** Mapping uses the documented HTTP statuses only (401, 402, 403, 400/413, 429, 5xx); the `error`
  text is never read or shown. The test error body uses the documented `code` with placeholder `error` text.
- **Host specifics.** That the host stores `secret` settings encrypted, gives an App plugin `IHttpClientFactory` with
  a client named after the plugin id (seen in the host's `PluginLoader.RegisterHttpClient`), resolves
  `ILogger<OrderScreener>` for the constructor, and serialises `PluginReply.Json` bodies with the
  `JsonPropertyName` names used here, were read from the host source, not exercised.
- **Table column members.** The view's `columns[].field` and `format` follow the admin panel renderer
  (`PluginTableBlock.vue`); they are not described in the SDK README.
- **Older hosts.** On a store without `IPluginStoreAdvanced` the claim is read-then-write; a claim left by a process that
  died there never expires, which keeps that order in review (fail closed) until the key is removed.

## Host requirement

Built on `Hostpanel.Sdk` **3.19.0** (pinned in `Directory.Packages.props`), manifest version 2, for host **0.12.0** or
later (`minHostVersion`).

**Requires the next SDK release.** `IFraudScoringPlugin` and the `fraudScoring` capability are on the SDK's unreleased
fraud-scoring branch; the latest released SDK, 3.18.0 (host 0.11.0), does not have them. Until the next SDK is on
nuget.org, restore needs a locally packed SDK through the commented `local` feed in `nuget.config` (never committed
enabled), and no release can be tagged. The SDK version 3.19.0 and the host version 0.12.0 are provisional: when the
SDK is released, set both from the SDK's `PluginSdkHostReleases` table and `PluginManifestTests`.

## Settings

Configured on the Integrations page after installing the plugin. The operator guide is
[docs/operator.md](docs/operator.md).

| Key | Type | Required | Meaning |
|---|---|---|---|
| `accountId` | text | yes | The MaxMind account ID (digits only). |
| `licenseKey` | secret | yes | A license key of that account with minFraud access. |
| `service` | select: `score`, `insights` | no | minFraud Score or Insights; default `score`. |
| `reviewThreshold` | number 0-100 | no | Risk score from which an order is held for review; default 30. |
| `rejectThreshold` | number 0-100 | no | Risk score from which an order is rejected; default 75, not below the review threshold. |
| `hashEmail` | boolean | no | Send an MD5 hash of the address and the domain instead of the plain address; default on. |

## Testing status

Tested against vendor test environment: not yet.

The unit tests run the plugin against a local stub of the minFraud API. Before the first live use, run through the
assumptions listed above and in the operator guide on a MaxMind account.

## Development

Rules for changing this repository are in [rules/](rules/README.md). Build and test in a container with the
repository's `.editorconfig`; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

CI (`.github/workflows/ci.yml`) builds, tests and stages the unsigned package (the assembly, `plugin.json`,
`CHANGELOG.md` and `views/`, never `Hostpanel.Sdk.dll`) on every pull request. Releases are made only by a maintainer by
pushing a `vX.Y.Z` tag: `.github/workflows/release.yml` builds, tests, packs, signs the package with the
`PLUGIN_SIGNING_KEY` secret of the protected `release` environment, attaches the zip to the GitHub release and uploads
it to the marketplace, as described in [rules/plugin.md](rules/plugin.md).

License: proprietary, all rights reserved by Innovayse (see `LICENSE`).
