# MaxMind minFraud: operator guide

The plugin sends order data to MaxMind's minFraud service, gets a risk score from 0.01 to 99, and records an
**approve**, **review** or **reject** verdict for the invoice.

## Setting it up

1. Get a MaxMind account with minFraud Score or Insights access and create a license key.
2. In the admin panel, open the plugin settings and fill in:
   - **Account ID**: digits only.
   - **License key**: saved as a secret; it is never shown again, logged or returned.
   - **Service**: Score (default) or Insights.
   - **Review from risk score** (default 30) and **Reject from risk score** (default 75). The review value may not be
     above the reject value; invalid values stop screening until fixed.
   - **Send email as MD5 hash** (default on).
3. On a client's page, use **Test connection** in the *Fraud screening (minFraud)* panel. It sends one lookup with a
   documentation-only IP address and no personal data, and uses one query of your MaxMind account.

## Verdicts

- Score at or above *Reject* → **reject**; at or above *Review* → **review**; below → **approve**.
- A custom rule on your MaxMind account can make the verdict stricter (reject or manual review), never looser.
- If MaxMind cannot be reached, times out, refuses the request or answers something invalid, the verdict is
  **review**. An order is never approved because the check failed.
- Each invoice is screened once. The verdict is kept, so retries do not cost another lookup. A **review** caused by a
  failure is not retried automatically: decide it by hand.

The verdict, score, reason and time are shown per invoice in the *Fraud screening (minFraud)* panel on the client page.

> Current limitation: the plugin SDK cannot yet hold an order before activation or share the order's IP and billing
> address. Until that host change exists, screening is started from the panel and uses the email, amount and currency
> only. See the plugin README, "SDK gaps".

## Personal data sent to MaxMind (for your privacy policy)

Sent for each screened order, only when present and valid:

| Data | Sent as |
|---|---|
| Client email address | MD5 hash of the lower-cased address plus the email domain (default), or the plain address when hashing is off |
| Order total and currency | As on the invoice |
| Invoice number | As the transaction id, so a lookup can be matched in MaxMind's portal |
| IP address of the order | Plain IP address (only once the host shares it; not sent today) |
| Billing name, company, street, city, region, postal code, country, phone | Plain text (only once the host shares it; not sent today) |

Not sent: passwords, full card numbers, the license key to anyone but MaxMind, or anything else from the client profile.

MaxMind processes this data under its own terms and privacy policy as the provider of the minFraud service; mention
MaxMind, Inc. as a recipient of order data for fraud prevention in your privacy policy.

Stored by the plugin in the host database: the verdict, risk score, reason, time and MaxMind's response id per invoice.
No email, address or IP address is stored by the plugin.

## Pre-creation scoring (host fraud check)

The plugin declares the `fraudScoring` capability (SDK `IFraudScoringPlugin`, unreleased at the time of writing). When it
is enabled, the host asks it for a score before a registration or an order is created and adds the answer to its own
fraud signals. This lookup sends only the caller's IP address, the domain of the e-mail address and the billing country.
No e-mail address (plain or hashed), name, street address or amount is sent, and nothing is stored by the plugin. If the
service fails, times out or the settings are unusable, no score is given and the host decides with its own signals.
Each lookup may be billed by the vendor.
