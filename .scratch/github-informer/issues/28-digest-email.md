# 28: Digest email

Spec: [GitHub Informer spec](../spec.md)

**What to build:** recipients get a weekday-morning Digest of the counts with day-over-day deltas, each linking to the matching dashboard view.

**Blocked by:** 19 (Page shell, Organization theme, light/dark and banner), 20 (Daily Counts, deltas and purge), 21 (Coverage and failure states), 27 (Cli `snapshot` command)

**Status:** resolved

- [x] A Components Razor class library holds the count-table components; the dashboard and the Digest both use them.
- [x] `digest send` renders HTML (via `HtmlRenderer`) plus a plain-text alternative. Content:
  - a totals row, then one row per Watched Repo with columns per Alert Family × level, the Secret Scanning count and the Open PR count;
  - deltas;
  - links to the filtered dashboard via the configured base URL;
  - the last-harvested time, a stale warning and No data yet repos;
  - an email-sized banner embedded as an inline image;
  - no charts.
- [x] Always sent, even when everything is zero.
- [x] Sent with MailKit to the relay (host and port from Cli settings, default 25, STARTTLS when offered, no auth today). Sender and Reply-To from shared settings; recipients from Cli settings.
- [x] Reads only the database; never calls GitHub.
