# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.2] - 2026-12-04

### Added

- The listing icon: the official MaxMind logo from the vendor's website, shipped as `assets/icon.png` and named
  by `icon` in `plugin.json`, so the marketplace and the admin show it instead of the colour block.

## [1.0.1] - 2026-12-03

### Fixed

- The documentation, support and repository links point to the plugin's real repository
  (`innovayse/hostpanel-maxmind`); they led to a repository that does not exist.

## [1.0.0]

The first release; the version in `plugin.json` and the project is 1.0.0, and the release tag is `v1.0.0`.

### Added

- Fraud scoring for the host (`IFraudScoringPlugin`): rates a registration or an order before it is created with the
  MaxMind minFraud Score or Insights service, and answers no score (never an exception) when the plugin is not set up
  or the service fails.
- Screening of an invoice with an approve, review or reject verdict from operator thresholds, stored once per invoice
  so a retry never bills twice, failing closed to review; the verdicts on the admin client page; a connection test.
- Built on `Hostpanel.Sdk` 3.19.0, manifest version 2, for host 0.12.0 or later. **Requires the next SDK release:**
  `IFraudScoringPlugin` (capability `fraudScoring`) is not in any released SDK yet (3.18.0 is the latest), so this
  version cannot be built from nuget.org or released until that SDK and the host release that ships it are out. The SDK
  version 3.19.0 and the host version 0.12.0 are provisional; confirm both against the SDK's `PluginSdkHostReleases`
  table before tagging. Not yet tested against the vendor's test environment.
