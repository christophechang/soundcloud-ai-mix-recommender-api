# Changelog

Notable changes to the SoundCloud Mix Recommender API.

## v1.72

### Chores

- **Dependencies.** System.ServiceModel.Syndication 11.0 (RSS parsing), NUnit 5.0, NUnit3TestAdapter 6.4 and Microsoft.Extensions.Caching.Memory 10.0.15 in the Azure project, level with the rest of the solution. Two tests now await `Assert.ThrowsAsync`, as NUnit 5's analyser requires.
- **Swashbuckle 11 and Microsoft.OpenApi 3 held until .NET 11.** Swashbuckle 11 needs Microsoft.OpenApi 3, which Microsoft.AspNetCore.OpenApi 10 does not allow, so Dependabot ignores their major updates until the .NET 11 upgrade (#220).

704 tests, 0 warnings.

## v1.71

### Fixes

- **503 when OpenAI or Azure Storage is unavailable.** The API answers `503` instead of `500` when OpenAI or Azure Storage is throttled (`429`), times out (`408`), errors (`5xx`) or cannot be reached, including when every SDK retry fails without a response. Client errors such as a missing or forbidden blob, or a rejected OpenAI key, stay `500` so misconfiguration is not hidden behind a retryable status.

### Chores

- **Dependencies.** Azure.Storage.Blobs 12.30, OpenAI 2.15, Microsoft.Extensions 10.0.15, Microsoft.OpenApi 2.13, StyleCop.Analyzers 1.3 and other minor/patch bumps; the code is updated for the new StyleCop rules (modifier order, tuple element names, inherited parameter names), with no behaviour change.
- **Deploy workflows share one App Service settings definition.** Dev, QA and prod apply their app settings through a local composite action (`.github/actions/appservice-settings`) instead of three copies of the same block; setting names, values and secret sources are unchanged. Dependabot also scans the new action directory.
- **Test fixtures split.** The two largest test fixtures are partial files grouped by concern; no test file exceeds 500 lines.

704 tests, 0 warnings.

## v1.70

### Breaking

- **MixLab Anywhere API removed.** Every `api/mixlab` route (runs, maps, feedback, history, uploads) is gone, along with its use cases, contracts, blob storage, DI wiring, the `MixLab` and `Azure:MixLab` config sections, the `mixlab.changsta.com` CORS origin and the MixLab settings in the three deploy workflows. The single-tenant MixLab site is retired, so no live client depends on it. The catalogue, radio and recommend endpoints are unchanged.

### Fixes

- **Catalogue flush no longer times out the prod deploy.** `POST /api/catalog/flush` now returns `200 {flushed:true}` as soon as the cache is invalidated and rewarms in the background (rewarm failures are logged, not thrown). The prod deploy's flush step fails only on a rejected secret; a Cloudflare 524 or timeout is a warning, after which it polls the catalogue until it answers, and warns when that answer may still be the previous response.

### Chores

- **Dependabot runs monthly** with one catch-all minor/patch group per ecosystem, so at most one routine dependency PR per ecosystem a month; major bumps and security updates still arrive as their own PRs. Security-update PRs open against `main`, so their base is changed to `develop` before merging.
- **Stale docs retired.** The superseded automation lifecycle doc is deleted and every implementation plan is marked as shipped.

686 tests, 0 warnings.

## v1.69

### Features

- **Live SoundCloud play and like counts: `GET /api/catalog/stats`.** Returns `200 { "items": [ { "id", "plays", "likes" } ] }` for every public track on the account, where `id` is the catalogue mix id (`tag:soundcloud,2010:tracks/<id>`) and each count is an integer or `null`; or `204` when the feature is switched off, credentials are not configured, the user id cannot be derived from `SoundCloud:RssUrl`, SoundCloud or its token endpoint failed, or the fetch ran out of time. Both carry `Cache-Control: no-store`. Counts are read through one paged `/users/{id}/tracks` call under an app `client_credentials` token and are never persisted: a single in-process entry holds a success for `SoundCloud:StatsCacheSeconds` (default ten minutes) and a failure for sixty seconds.
- **The fetch is all-or-nothing and owned by the provider.** A failed page, a page without `collection`, a track without a positive id, a `next_href` off `https://api.soundcloud.com`, or more than twenty pages fails the whole fetch rather than returning a truncated catalogue. Concurrent callers on an expired entry share one fetch that runs under its own six-second budget, so a visitor who disconnects cancels only their own wait and never writes a failure into the entry.
- **The app token is cached and guarded.** It is reused until sixty seconds before expiry, dropped when the API answers `401`, and only ever sent to the API host. After the token endpoint answers with a 4xx no token request is sent for fifteen minutes, so wrong or rate-limited credentials cannot spend the app's token-issuance budget; 5xx, network failures and timeouts stay retryable.
- **Configuration.** New keys under `SoundCloud`: `ClientId`, `ClientSecret`, `StatsEnabled` (default `true`, the kill switch) and `StatsCacheSeconds`. The deploy workflows pass the credentials from the `SOUNDCLOUD_CLIENT_ID` and `SOUNDCLOUD_CLIENT_SECRET` environment secrets. Missing credentials do not fail startup; the endpoint answers `204` until they exist.

991 tests, 0 warnings.

## v1.68

### Features

- **`model` run flag.** `POST /api/mixlab/runs` accepts an optional `model` flag choosing which Claude model the run uses: `claude-sonnet-5-5`, `claude-opus-5-5` or `claude-haiku-5-5`. Any other value is rejected with `400` naming the field, as for `mode`, `risk` and `directions`; omitted or `null` leaves the engine default. Persisted verbatim into the run manifest as camelCase `model` (`null` when unset, like the other optional flags). Existing enqueue payloads are unaffected.

## v1.67

### Features

- **A concept can be shortlisted: `PUT /api/mixlab/runs/{id}/concepts/{conceptId}/shortlist`.** Body `{shortlisted: true|false}` sets a `shortlisted` flag on that concept in the run manifest → `204`, `404` for an unknown run or concept, `400` when the field is missing or not a boolean. Idempotent. This is the operator marking "I intend to make this cut", and it is deliberately **not** feedback: no `MixLabFeedbackEvent` is queued, so nothing about shortlisting reaches engine history. Manifests written before this field omit it and read as `false`.
- **The run archive index carries `shortlistedCount` and `playedCount`.** Both are derived from the run's manifest — starred concepts, and concepts whose feedback verdict is `played` or `played_modified` — and are refreshed on every shortlist and feedback write. Manifest and index are separate blobs with separate ETags, so the refresh happens inside the index's ETag retry loop and re-reads the manifest on each attempt: because a competing writer always writes its manifest before its index, the writer that loses the race still sees the winner's manifest and the two converge. The refresh is deliberately **best-effort** — the manifest write has already landed by then, so any index failure (a lost ETag race, a blob-service error, a transport fault) is logged and the counts left stale rather than failing a request that succeeded; only cancellation propagates. Counts are therefore a projection to be treated as a hint and repaired by the reindex below, never a source of truth. Entries written before these fields existed omit them and read as `0`.
- **`POST /api/mixlab/runs/reindex` recomputes those counts from the manifests** → `200 {runs: n}`, where `n` is the number of runs whose manifest was read. Idempotent, and it applies the numbers with a copy-on-write over whatever the index holds at write time rather than replacing the array, so a concurrent worker claim or complete cannot be clobbered. Runs whose manifest is missing keep their entry unchanged. This is the backfill for legacy entries and the repair for the drift windows that exist — a crash between a manifest write and its index write, or a count refresh that exhausted its retries. Manual only: the sweep is not a snapshot, so a write landing mid-sweep is overwritten until the next run. Run it once per environment after deploying.

### Fixes

- **Feedback verdicts on `GET /api/mixlab/runs/{id}` now carry their wire spelling.** The blob layer writes `played_modified` (per the architecture doc's §5.3 contract) but that response serialised the enum through a generic camelCase string-enum converter, emitting `playedModified` — a spelling no consumer recognises. A cut marked "played, modified" therefore counted as played on the server while reading as unknown on the client. The dedicated verdict converter moved from the Azure infrastructure project into `Core.Contracts`, beside the wire-value constants it now shares a switch with, so the API and the blob layer serialise identically by construction rather than by two switches staying in sync.

902 tests, 0 warnings.

## v1.66

### Fixes

- **A run delete can no longer be undone by the engine's history sync.** `DELETE /api/mixlab/runs/{id}` now returns `409` while any run holds a live claim (claimed within `MixLab:ClaimLeaseMinutes`), not only when the target run itself is active. The worker adopts the concept-history document at the start of a run and pushes its own copy back at the end, and that push's conflict path re-adds run ids the remote no longer has — silently resurrecting the entry a concurrent delete had just purged. The resurrected entry belonged to no manifest and no index row: invisible in the archive, still steering novelty scoring and feedback multipliers, and unreachable by a second delete. Queued-but-unclaimed runs and runs whose claim has gone stale do not block a delete — neither holds a pre-purge snapshot.
- **Deleting a run drops its pending feedback events.** Events queued in `feedback/pending.json` for a deleted run could only ever be skipped as unmatchable by the engine; they are now removed as part of the delete. Nothing is written (so no ETag churn under a worker ack) when the run has nothing pending.

## v1.65

### Features

- **`trackPool` run flag.** `POST /api/mixlab/runs` accepts an optional `trackPool` flag — a JSON-serialised track-pool restriction pinned for the run ("Run this block" in mixlab-web). Validated as a non-empty JSON-object string of at most 16000 characters and persisted verbatim into the run manifest; the worker maps it to the engine's `--track-pool`, which owns full validation. Existing enqueue payloads are unaffected. Runs pinned this way carry a `/block` suffix on `FlagsSummary` in the run archive index, alongside the existing mode/risk/directions summary.

## v1.64

### Features

- **`directionSpec` run flag.** `POST /api/mixlab/runs` accepts an optional `directionSpec` flag — a JSON-serialised library-map direction entry pinned for the run ("Run this direction" in mixlab-web). Validated as a non-empty JSON-object string of at most 8000 characters and persisted verbatim into the run manifest; the worker maps it to the engine's `--direction-spec`, which owns full validation. Existing enqueue payloads are unaffected.

## v1.63

Adds the MixLab library-map job endpoints under `/api/mixlab/maps` — request, worker claim/complete/fail, and read back a per-upload Camelot-wheel map, all persisted to the existing MixLab blob container. New endpoints only; no changes to existing routes, DTOs, status codes or config.

### Features

- **`POST maps`, `POST maps/claim`, `POST maps/{uploadId}/result`, `POST maps/{uploadId}/fail`, `GET maps/{uploadId}`.** Mirrors the run-queue lifecycle (`MixLabRunsController`) for library-map jobs. `POST maps` resolves `uploadId` (or the literal `latest`) and requests or refreshes a `queued` job — `202` with the job (camelCase), `404` distinguishing an unknown upload id from no uploads existing yet, `400` when `uploadId` is missing. `POST maps/claim` claims the oldest queued job for a worker — `200` with the job, `204` when nothing is claimable; `workerId` presence/shape validation mirrors `MixLabRunsController.ClaimAsync` exactly. `POST maps/{uploadId}/result` accepts the engine's payload verbatim (`[RequestSizeLimit(32MB)]`) and marks the job succeeded (`204`, `404` if the job isn't running). `POST maps/{uploadId}/fail` records an error and marks the job failed (`204`/`404`). `GET maps/{uploadId}` returns `{ job, payload }`, embedding the stored engine JSON unescaped rather than as a JSON-encoded string; `payload` is `null` for any job that hasn't succeeded, including a succeeded job whose payload blob is unexpectedly missing, which still returns `200` rather than crashing.
- **Result payloads are validated as JSON at push time, not read time.** `ICompleteMixLabMapUseCase` stores the engine payload verbatim and never parses it, so `POST maps/{uploadId}/result` rejects a non-JSON body with `400` before anything is written. The alternative — deferring the check to `GET`, which parses the stored bytes to embed them unescaped — would turn one bad worker payload into a `500` on every later read instead of a single rejected write.
- These endpoints ship dormant: the worker does not yet claim map jobs and the web overlay that would display them doesn't exist yet. Both land in a follow-up.

### Internal

- `AddMixLabAzureServices` now registers `IMixLabMapRepository` alongside the other blob-backed MixLab repositories. The map use cases added in the prior milestone step already depended on it, but nothing had wired it into DI yet.

837 tests, 0 warnings.

## v1.62

Guards for the class of bug that has been slipping through, and a deploy that invalidates its own cache. No route, DTO, status-code or config changes.

### Fixes

- **A prod deploy now flushes the catalogue cache as its final step.** The hourly agent invalidates on catalogue changes, which covers content; nothing invalidated on code changes, so a deploy that altered how the schedule is computed from an unchanged catalogue served the previous cached answer. This read as a failed deploy twice: v1.59's `relaxedRules` was absent from the payload after a green deploy, and v1.60's retuned BPM targets showed zero of 72 slots changed. The job now fails if the flush does not return 200 — a deploy that cannot invalidate has not really shipped.

### Tests

Six real defects surfaced this week that 750 passing tests did not see, because they asserted that machinery ran rather than that it produced the right answer. Three guards, each verified by reintroducing the bug it was written for and watching it fail.

- **Mapping completeness.** A fully-populated `RadioHourSlotDto` goes through the controller and every `RadioSlotVm` property is asserted non-default. `RelaxedRules` shipped unmapped and still serialised — as an empty array — so no serialisation or schema test could see it. Catches the same omission for fields that do not exist yet.
- **Wire contract.** Reflection over every view model asserts each public property reaches the JSON under a camelCase name. Note it does *not* catch an unmapped field, since the property still serialises; that is why the mapping test above exists separately.
- **Scheduling outcome.** Given a catalogue spread across every energy value, every slot must pick a mix whose energy suits that daypart — the property the product actually cares about, and one nothing asserted while `Pick()` shuffled the whole candidate set. The inverse is asserted too: when the catalogue genuinely cannot fill a daypart, the mismatch scores zero rather than being waved through.

777 tests, 0 warnings.

## v1.61

The scheduler now uses the scores it computes. No route, DTO, status-code or config changes.

### Fixes

- **Slot selection is confined to the best-scoring candidates.** `Pick()` shuffled every candidate and returned the first, discarding the ordering `ScoreAndFilter` had just produced. Scoring therefore only decided membership of the `>= 4.0` set and never which record won — and since almost the entire pool clears that threshold in most slots (46 of 46 on Origin FM, 30 of 30 on Killa FM, 48 of 49 on Tooz FM), the result was a uniformly random unused mix per hour, with every scoring term inert. This is why the retuned targets and weights in v1.60 changed none of the 72 slots in the live schedule.

  Selection now rotates among the top 5 by score. The seeded shuffle is kept deliberately — the same record must not land on the same hour every week — but it now rotates among the best fits rather than the whole pool.

  Modelled against the live catalogue, the share of slots whose pick matches the daypart's energy rises from 13–76% to **100% in 16 of 18** station/slot pairs.

### Notes

- The two pairs that do not reach 100% are catalogue gaps, not scheduling faults: neither Tooz FM nor Killa FM owns any `chilled` or `low` energy records, so nothing can fill the comedown hours on those stations correctly.

## v1.60

Radio scheduling targets now come from each station's own catalogue. No route, DTO, or status-code changes; `config/radio.json` changes shape.

### Fixes

- **BPM targets are derived per station instead of from a shared absolute curve.** The daypart curve swung 62 BPM from comedown to dead of night, while the widest station catalogue spans 46 BPM and the narrowest 10. A single curve plus a per-station `BpmOffset` cannot fit that. Measured against the live catalogue, **8 of 18 station/slot targets fell outside the station's actual BPM range**: Origin FM's morning asked for 107 against a pool starting at 116, and Killa FM's dead of night asked for 210 — 36 BPM above anything in the catalogue. On those slots the heaviest scoring term returned zero for every candidate, so selection fell through to whatever else ranked.

  Slots now carry a `BpmPercentile`, which the scheduler resolves against that station's own BPM distribution, nudges by the day-of-week adjustment, then clamps back inside the pool. The day's arc is preserved — the percentiles ascend exactly as the old curve did — but each station expresses it in the range it actually owns. Every target is now reachable by construction, asserted for all slots, days and pool shapes.

- **Energy and BPM swap weights, 5/8 to 8/5.** Within a single station tempo barely varies, so as the heaviest term BPM was ranking candidates on a dimension that hardly moves. Energy is what separates a 3am record from a 9am one and it varies across the whole pool.

### Notes

- The single `hardcore` mix stays on Tooz FM. Its genre suggests Killa FM's 164–174 band, but the record runs at 133 BPM; moving it would have dropped Killa's pool floor by 31 BPM and skewed every percentile on that station.
- This does not explain every off-format placement. A record can still land in the wrong hour through pool exhaustion or the scheduler's relaxation ladder — which is what `relaxedRules` (v1.59) reports.

### Breaking (configuration only)

- `Radio:Slots[].BaseBpmTarget` is replaced by `Radio:Slots[].BpmPercentile` (0–100).
- `Radio:Stations[].BpmOffset` is removed; per-station calibration is now implicit in the catalogue.

## v1.59

The radio scheduler's own confidence signal reaches clients. Additive — no route, existing DTO field, or status code changes.

### Features

- **`relaxedRules` is now returned on every radio slot.** `RadioScheduler` fills a slot through a five-stage ladder, dropping one constraint at each stage — artist repetition, then genre clustering, then the 4.0 score threshold, then finally permitting a same-station same-day repeat. It already recorded which rules it dropped, and `GetRadioScheduleUseCase` already carried that onto `RadioHourSlotDto`, but `RadioController.MapSlot` never mapped it, so the signal stopped at the API boundary and no client could see it.

  Consumers could not distinguish a considered placement from a compromise, and presented every slot with equal confidence — including slots the scheduler itself had flagged as a fallback. An empty list means a clean match; a non-empty list names the rules dropped, in the order they were dropped.

  `relaxedRules` is kept separate from `warnings`: `warnings` carries `AuditWarnings`, which is data quality (an unknown energy value on a mix), while `relaxedRules` is scheduling confidence. The wire name is pinned by test rather than left to serializer defaults, since clients key off it.

### Docs

- Committed pending design plans under `docs/superpowers/plans/`, the radio stations API handover v2, the now-spinning API notes, and a catalogue snapshot. `CLAUDE.md`'s release section now points at the `deploy-release` skill rather than restating the steps.

## v1.58

One production bugfix plus the weekly dependency backlog. No route, DTO, or status-code changes to existing endpoints.

### Fixes

- **MixLab run-queue write conflicts no longer surface as HTTP 500.** A `MixLabConcurrencyException` from the worker-claim path now maps to `503 Service Unavailable` in `GlobalExceptionMiddleware`, alongside `HttpRequestException` and `TimeoutException`, so a transient claim conflict is reported as retryable rather than as a server fault. Fixes #161.

### Dependencies

- `Swashbuckle.AspNetCore.Swagger` / `Swashbuckle.AspNetCore.SwaggerGen` 10.1.3 → 10.2.3; `Microsoft.AspNetCore.OpenApi` 10.0.9 → 10.0.10.
- `Microsoft.Extensions.*` (DependencyInjection.Abstractions, Logging.Abstractions, Caching.Memory, Options, Options.ConfigurationExtensions, Configuration.Abstractions) 10.0.3 → 10.0.10.
- Test dependencies: `coverlet.collector` 6.0.4 → 10.0.1, `FluentAssertions` 8.8.0 → 8.10.0, `Microsoft.NET.Test.Sdk` 18.0.1 → 18.8.1, `NUnit` 4.3.2 → 4.6.1, `NUnit.Analyzers` 4.7.0 → 4.14.0, `NUnit3TestAdapter` 5.0.0 → 6.2.0.
- CI actions: `actions/checkout` v4 → v7, `actions/setup-dotnet` v4 → v6 (clears the Node.js 20 deprecation warning on those actions).
- Held back `Microsoft.OpenApi` 3.9.0 (#157): the 3.x major is incompatible with the current ASP.NET Core OpenApi source generator and fails the build.

## v1.57

Two internal refactors that remove long-standing maintenance traps, plus the backlog of dependency updates. No route, DTO, or status-code changes.

### Changed

- **Radio stations and slot targets moved into configuration.** The three stations and their per-slot BPM/energy/warmth targets were static readonly fields, so tuning a target or swapping a genre meant a code change and a redeploy for what is product tuning. They now come from `config/radio.json`, bound to `RadioOptions` and resolved into `RadioDefinitions`. Startup validation rejects the failure modes that are otherwise silent — an empty station list, a station with no genres, a non-canonical genre (scheduling matches normalised values, so `Drum & Bass` would schedule nothing), duplicate station ids, anything other than exactly one default station, unknown or missing slot keys, and energy values the scorer does not know. The scoring algorithm itself stays in code: slot hour boundaries, day-of-week BPM adjustments, and the energy vocabulary.
- **`BlobBackedMixCatalogueProvider` split into collaborators.** It owned blob read, RSS fetch, genre normalisation, intro hydration, related-mix scoring, mood enrichment, warmth scoring and write-back in a single method. It is now a coordinator — cache, rebuild lock, and a load → merge → hydrate → persist sequence — at 145 lines, down from 347. Write-back was previously gated on six separate booleans, so adding a derived field meant remembering to add a seventh or it would silently never persist; the hydrator now returns one aggregated flag. The two optional mood-enrichment dependencies became required on a single collaborator, with null implementations for environments running without AI enrichment.

### Fixes

- **The recommender prompt cache is invalidated for the v1.55 prompt change.** v1.55 changed `MixPromptBuilder` (rule 10b) without bumping `PromptVersion`, so responses cached under the previous prompt were still being served. Prompt rule 10d additionally covers slot/energy request wording such as `mid-high`.

- **Hyphenated energy values are no longer forbidden as `why` anchors.** v1.55 added `low-mid` and `mid-high` to the prompt's list of "invented adjective phrases" and told the model that an energy anchor is "never a compound of two energy values". Both are in fact canonical energy values — 5 mixes in the live catalogue are `mid-high` and 1 is `low-mid` — so the rule instructed the model not to use those mixes' own energy as evidence. Rule 10b now names the hyphenated values as real and tells the model to use them when, and only when, they are the block's energy. `PromptVersion` bumped again to invalidate anything cached under the bad rule.

### Dependencies

- `OpenAI` 2.1.0 → 2.12.0; `Azure.Identity` 1.13.2 → 1.21.0; `Azure.Storage.Blobs` 12.24.0 → 12.29.1; `Microsoft.AspNetCore.OpenApi` 10.0.2 → 10.0.9.
- CI/deploy actions: `actions/upload-artifact` v4 → v7, `actions/download-artifact` v4 → v8 (a matched pair — v8 adds the direct-download support for v7's direct uploads), `azure/login` v2 → v3.
- Dependabot now targets `develop` on both ecosystems. It was opening against the default branch, so every dependency PR bypassed the `develop → main` release flow.

### Internal

- The unit suite grew from 701 to 739 tests.

## v1.56

Collapses three incompatible error shapes into one. Every non-2xx response is now an RFC 7807 `ProblemDetails` served as `application/problem+json` with camelCase property names. Success responses are unchanged.

### Changed

- **One error contract across the whole API.** The exception middleware returned PascalCase `{Error, CorrelationId}`, controllers and the auth filter and the rate limiter returned camelCase `{error}`, and `[ApiController]` model validation returned framework `ValidationProblemDetails` — three shapes a client had to branch on. All ~40 error sites now return the same body: `title`, `status`, `detail`, plus `error` and `correlationId` carried as ProblemDetails extensions, which serialise at the JSON root. Seven sites that previously returned a bare `500` with no body at all now return one.
- **Model-validation failures keep both `traceId` and the per-field `errors` dictionary**, and gain `error`/`correlationId` to match every other response.
- **The radio `503` keeps `stationId`** as an extension.
- **`429` responses** are `ProblemDetails` and still carry `Retry-After: 60`.

### Breaking

- **The PascalCase `Error` and `CorrelationId` fields are gone**, replaced by camelCase `error` and `correlationId`. Only the global exception middleware emitted the PascalCase form. The three known consumers (changsta.com, mixlab-web, the MixLab worker) are unaffected — two never parse the error body, and changsta.com already read camelCase `correlationId`, so this fixes a latent bug there rather than causing one.

### Internal

- Error bodies are built by a single `ApiProblem` factory whose result helpers return the same result types the actions returned before, so no caller changed.
- Dropped `[Produces("application/json")]` from the controllers: its filter overwrote the result's content type, which is why error responses were still being served as `application/json`. Success responses are unaffected.
- Removed the now-unused `ErrorResponse` model.
- The error contract is documented in the README API reference.
- The unit suite grew from 691 to 701 tests.

## v1.55

Hardens two error paths found by working through the open bug reports against production telemetry. No route, DTO, or status-code changes.

### Fixes

- **A failure to log can no longer cost the caller its error response.** Production returned two 500s with no `Unhandled exception.` log line: capturing the original exception's detail threw inside `GlobalExceptionMiddleware`, which suppressed both the log and the response body. The log call is now wrapped, falling back to a detail-free record so the failure is never silent, and the middleware rethrows when the response has already started rather than writing a truncated body under a misleading status.
- **One unverifiable `why` anchor no longer discards every recommendation.** An anchor that could not be matched to the MIX block threw out of `ParseAndValidate`, which the retry loop caught — discarding the whole AI response and spending another paid OpenAI completion. Production hit this with anchor `mid-high` on a mix whose energy is `peak`. Early attempts stay strict so the model is still told what it got wrong; on the final attempt an unverifiable anchor is dropped instead, and a result is excluded only once no verified anchor remains. Anchors are never rewritten to fit, so every anchor returned to a caller is still server-verified.
- **`Cache-Control` is assigned rather than appended** on the catalog titles and compass endpoints, so a value set upstream cannot produce a duplicate header.

### Internal

- Prompt rule 10b now names compound energy values (`low-mid`, `mid-high`) explicitly.
- First test coverage for `CatalogProjections.MixTitles` and `GetMixTitlesAsync`. The unit suite grew from 677 to 691 tests.
- `infra/shared/plan-prod.bicep` carries a header explaining that it documents an existing plan and is for idempotent redeployment only — the API's web apps run on it.

## v1.54

Adds API support for MixLab's playlist-completion mode and BPM/year collection filters, plus a read endpoint that lists the playlist names inside a stored Rekordbox upload. Additive — no existing routes, DTOs, or status codes change, and `genre` remains required.

### Features

- **Five new run flags accepted at enqueue.** `MixLabRunFlags` gains `Playlist` (string), `MinBpm`/`MaxBpm` (double), and `MinYear`/`MaxYear` (int), persisted verbatim into the run manifest so the worker can rebuild the `./mixlab` argv. `POST /api/mixlab/runs` validates them against the same limits the web app enforces: BPM `40–260`, year `1900–2100`, `playlist` non-empty when present. Inverted ranges (`minBpm > maxBpm`, `minYear > maxYear`) are rejected, and a non-integral year (e.g. `2000.5`) is rejected rather than silently truncated.
- **`GET /api/mixlab/uploads/{id}/playlists`.** Returns the playlist paths inside a stored collection so the web app can autocomplete a seed playlist instead of asking the user to type an exact Rekordbox name. Resolves the literal id `latest` via the existing upload-open path, gunzips the stored blob, and parses the `<PLAYLISTS>` tree with a hardened reader (`DtdProcessing.Prohibit`, no external resolver). Paths are returned as `folder/name` with Rekordbox's outer `ROOT` wrapper stripped, exactly mirroring the CLI's own `parse_playlists` — a mismatch here would produce names the engine cannot resolve. Unknown upload → `404`; unreadable or non-Rekordbox content → `400` rather than an unhandled exception.

### Internal

- The unit suite grew from 662 to 677 tests.

## v1.53

Fixes the `DELETE /api/mixlab/runs/{id}` endpoint being unreachable from the browser. The CORS policy never allowed the `DELETE` method, so preflight blocked the request client-side. No route, DTO, or status-code changes.

### Fixes

- **CORS now allows the `DELETE` method.** The `ChangstaSite` policy advertised only `GET`, `POST`, `PUT`, and `OPTIONS`, so the browser's preflight rejected the cross-origin `DELETE` from `mixlab.changsta.com` (surfacing as a generic "Load failed" with no response). Added `DELETE` to the allowed methods so the existing endpoint is reachable.

## v1.52

Adds a `DELETE /api/mixlab/runs/{id}` endpoint that removes a run and purges its concept-history entry. Additive — no existing routes, DTOs, or status codes change.

### Features

- **`DELETE /api/mixlab/runs/{id}`.** Deletes a run (manifest, artifacts, and archive-index entry) and purges its entry from the concept-history document so it no longer influences future runs' novelty scoring or feedback multipliers. Only a non-active run may be deleted — a `queued` or `running` run returns `409` so the delete never races an in-flight worker claim/complete. History is purged first (ETag + bounded retry, touching only the matching `run_id` entry), then the run blobs; both steps are idempotent so a retry converges.

### Internal

- The unit suite grew from 655 to 662 tests.

## v1.51

Adds **MixLab Anywhere** — a new set of endpoints under `/api/mixlab` that let the MixLab web client (`mixlab.changsta.com`) upload collections, drive a run queue worked by an external worker, sync history, and collect per-concept feedback, all persisted to Azure Blob storage. Purely additive: no existing routes, DTOs, or status codes change.

### Features

- **New `api/mixlab` endpoint group.** Uploads (`POST/GET uploads`, `GET uploads/{id}`), a run queue with a worker state machine (`POST runs`, `POST worker/claim`, `POST runs/{id}/complete`, `POST runs/{id}/fail`, `GET runs`, `GET runs/{id}`, and the `runs/{id}` `report`/`export`/`summary` reads), history sync (`GET/PUT history`), and concept feedback (`POST runs/{id}/concepts/{conceptId}/feedback`, `GET feedback/pending`, `POST feedback/ack`).
- **CORS now allows `https://mixlab.changsta.com`.** The shared policy also gains the `PUT` method and `Content-Encoding` request header, and exposes the `ETag` response header, for the MixLab client's history sync.

### Internal

- **Blob persistence layer for MixLab.** New domain models, `Core.Contracts` interfaces, and Azure Blob-backed repositories for uploads, runs, history, and feedback, wired through DI (`AddMixLabServices`) and provisioned by `infra/main.bicep` (a `mixlab` blob container).
- **New configuration.** `Azure:MixLab` (`ConnectionString`, `ServiceEndpoint`, `ContainerName` = `mixlab`) and `MixLab:ClaimLeaseMinutes` (`45`). The MixLab endpoints are guarded by a `MixLab:ApiSecret` bearer secret; like `Catalog:FlushSecret`, the app fails closed and refuses to start outside Development when it is unset.
- **Deploy workflows now inject `Azure__MixLab__ServiceEndpoint` and `Azure__MixLab__ContainerName`** (QA/Prod/Dev) so startup no longer depends on a manually-set portal app setting.
- The unit suite grew from 505 to 655 tests.

## v1.50

Adds each mix's `tracklist` (with cue points) to the radio stations endpoint so the "now playing" readout can render track cues. Additive and non-breaking — no existing fields, routes, or status codes change.

### Features

- **`GET /api/radio/stations` now returns `tracklist` on each embedded mix.** `stations[].currentSlot.mix` and `stations[].todaySlots[].mix` now include a `tracklist` array of `{ artist, title, cuePointSeconds }` entries, matching the shape the catalogue mix endpoint already emits (camelCase, order preserved, `cuePointSeconds` in integer seconds with `0` valid for the first track). The data was already loaded on the domain mix; the radio serializer simply projects it now. Consumers that ignore `tracklist` are unaffected.

### Internal

- The unit suite grew from 504 to 505 tests.

## v1.49

Fixes artist mix lookups 404ing for artist names containing a slash (e.g. `A Sides/Trex`). Also patches a known high-severity vulnerability in a transitive dependency. No routes, request/response shapes, or status codes change for existing data.

### Fixes

- **Artist mix lookups now support artist names containing `/`.** `GET /api/catalog/artists/{name}/mixes` and the equivalent catch-all route previously mis-segmented artist names with a slash, returning 404 for real artists like `A Sides/Trex`. The route now accepts the full remaining path as the artist name, stripping a trailing `/mixes` suffix if present.

### Internal

- Pinned `Microsoft.OpenApi` to `2.7.5` to resolve a known high-severity advisory ([GHSA-v5pm-xwqc-g5wc](https://github.com/advisories/GHSA-v5pm-xwqc-g5wc)) pulled in transitively via `Microsoft.AspNetCore.OpenApi` and `Swashbuckle.AspNetCore.Swagger`.

## v1.48

Fixes mixes whose tracklists were persisted empty by an older parser and never recovered. No routes, request/response shapes, or status codes change.

### Fixes

- **Stale empty tracklists are backfilled on refresh.** A mix first ingested before the parser understood its tracklist marker (e.g. a `Tracklist:` marker with a trailing colon, as used by timestamped/cue-point tracklists) had an empty tracklist persisted. The catalogue merge only re-synced a tracklist when the description text changed, so the improved parser could never heal those entries — the empty tracklist stayed stuck across every refresh. The merge now adopts the freshly parsed RSS tracklist when the stored one is empty but RSS yields a non-empty one, so affected mixes recover their tracklists (and cue points) on the next refresh.

### Internal

- The unit suite grew from 500 to 502 tests.

## v1.47

Tracklist cue points. The parser now understands numbered and timestamped tracklists, and each track can carry a start offset that surfaces on the per-mix tracklist responses. Purely additive — no routes, request/response shapes, or status codes change for existing data.

### Tracklist parsing

- The tracklist parser now reads **line numbers** (`1. Artist - Title`) and **cue points** — bracketed (`[4:08]`), bare (`04:08`), and `h:mm:ss` — in addition to the original `Artist - Title` format, in any combination. A `Tracklist:` marker with a trailing colon is recognised alongside the existing markers.
- A leading timestamp is treated as a cue point only when the line still parses as `Artist - Title`, so an artist literally named like a timestamp (e.g. `20:20 - Vision`) is preserved, and out-of-range values (e.g. `4:99`) are not mistaken for cues.

### API & persistence (additive)

- Each track gains an optional `cuePointSeconds` (whole seconds). It is persisted in the blob catalogue (omitted when absent, so existing entries stay byte-identical on rewrite) and surfaced on the per-mix tracklist responses (`GET /api/catalog/mixes`, `/api/catalog/mixes/{slug}`, `/api/catalog/artists/{name}/mixes`), emitted as `null` when a track has no cue point. A tracklist may carry cue points on all, some, or none of its tracks.
- The cross-mix aggregates (`/api/catalog/tracks`, `/api/catalog`) are unchanged. Existing cached catalogs and legacy tracklist formats continue to deserialise unchanged, and a malformed cue value is tolerated rather than failing the catalog read.

### Internal

- The unit suite grew from 473 to 500 tests.

## v1.46

Security hardening, operational robustness, and a large internal cleanup. No request/response shapes, routes, or status codes changed. Some intentional new behaviours and stricter startup configuration are called out below.

### Security

- **Global rate limiting.** Throttling previously applied only to `POST /api/mixes/recommend`. There is now a global per-IP default of 60 req/min on every endpoint, the `recommend` endpoint stays at 10 req/min, and the privileged endpoints (`flush`, `delete`, `diagnostics`) are limited to 5 req/min to slow brute force against the bearer secret. Over-limit requests get `429` with `Retry-After: 60`; `/health` is exempt.
- **Privileged-endpoint auth hardened and centralised.** The copy-pasted bearer-secret checks on catalog flush/delete and diagnostics are replaced by a single `[BearerSecret]` filter using a constant-time comparison. Authorisation now **fails closed**: outside Development the app refuses to start when `Catalog:FlushSecret` is unset, so those endpoints can never run unauthenticated.
- **Environment-aware CORS.** Allowed origins move to configuration (`Cors:AllowedOrigins`). Production serves only `https://changsta.com` and `https://www.changsta.com`; `http://localhost:8080` is appended in Development only. Startup rejects any non-https or localhost origin outside Development.

### Reliability & operations

- **ETag optimistic concurrency on the blob catalog.** Catalogue reads return the blob ETag and writes use `If-Match` (or create-only for the first write), so concurrent refresh/delete writers can no longer clobber each other. Admin deletes do a bounded read-modify-write retry; the deletion semantics (a mix still in the live RSS window can re-appear on refresh) are now documented.
- **Catalogue cache TTL corrected to 1 hour.** The merged-catalogue and RSS caches used a 24h TTL while documented as 1h; newly published mixes now appear within the hour as intended.
- **Cancellation propagates; failure counters added.** The "safe" RSS/blob/AI fallbacks no longer swallow cancellation. New OpenTelemetry counters surface RSS-fetch, blob read/write, mood-load, and AI-enrichment failures to Azure Monitor.
- **Empty recommendation results are cached** (short 5-minute TTL) so repeated "no match" queries don't re-hit OpenAI; a small backoff was added between AI validation retries.
- **App Service health check wired up.** `healthCheckPath: /health` is set in the Bicep web-app config so the platform can auto-heal a wedged instance.
- **Timezone resolution hardened.** The radio schedule's `Europe/London` lookup moved out of a static initialiser, falling back to UTC with a warning if tzdata is unavailable rather than poisoning the type.

### Configuration (action required on deploy)

- **`SoundCloud:RssUrl` is now required.** `appsettings.json` no longer ships a specific operator's feed; the app fails fast at startup until the value is supplied via environment variables or user-secrets. Set it per environment before deploying.
- **OpenAI model id aligned.** `appsettings.json` and the README now use `gpt-4o-mini`, matching what the deploy workflows already set in every environment. The inline `OpenAI__Model` was removed from the workflows so `appsettings.json` is the single source.
- CORS production origins are pinned in `infra/main.bicep` (`Cors__AllowedOrigins__*`).

### Validation & API behaviour

- **`maxResults` clamping locked down.** Out-of-range `maxResults` continues to be clamped to 1–20 (the effective value is returned as `maxResultsApplied`); behaviour is now covered by tests and the README wording was corrected.
- **Genre aliasing single-sourced.** All genre canonicalisation now flows through `GenreNormalizer`; the recommender's query analyser no longer keeps its own table (behaviour preserved).

### Internal / maintainability

- Deploy run-id discovery now filters by `head_sha` server-side instead of paging the latest 50 CI runs.
- `Mix` is now a record (`with`-expressions replace the shallow-copy helpers); the catalogue provider's `LoadSemaphore` is an instance field with the provider registered as a singleton; `RadioScheduler`, the OpenAI `ChatClient` construction, and the blob `BlobContainerClient` construction are wired through dedicated abstractions/factories; `MixCatalogController` projection logic and the catalogue merge logic were extracted into testable `CatalogProjections` and `MixCatalogueMerger`. The unit suite grew from 407 to 473 tests.

## v1.45

- **Bounded OpenAI request timeout.** OpenAI calls now use a configurable per-request network timeout (`OpenAI:TimeoutSeconds`, default 30 seconds), applied to both the recommender and the mood-weight enricher. A slow or unresponsive OpenAI endpoint can no longer stall a request indefinitely — previously it could hang for the SDK default and again across a retry, risking thread-pool exhaustion on the single instance. A fired timeout now returns a clean `503 Service Unavailable` instead of hanging or a misleading empty `200`, while genuine client cancellations still propagate. `OpenAI:TimeoutSeconds` is validated as positive at startup.

## v1.44

- **Mix slug in catalog response.** `GET /api/catalog/mixes` now includes a `slug` field on every item, derived from the SoundCloud permalink URL (e.g. `https://soundcloud.com/changsta/riddim-memory` → `"slug": "riddim-memory"`). Canonical identity for `/mix?mix=SLUG` deep links is now owned by the API rather than computed client-side.

## v1.43

- **Station rename.** Renamed radio station "Crucial FM" to "Tooz FM" (`slug: tooz-fm`).

## v1.42

- **Catalog flush resilience.** Blob write failures during a catalog refresh no longer surface as 500. Both the main catalog write and the mood-weight sidecar write now catch storage exceptions, log a warning, and continue serving the freshly-loaded in-memory catalog. The write is retried on the next flush.
- **Full-catalog slug lookup.** `GET /api/catalog/mixes/{slug}` now searches all mixes in the catalog instead of being capped at the first 200 entries, fixing 404s for older mixes.
- **Legacy now-spinning route restored.** `GET /api/catalog/now-spinning/program` is back as a compatibility alias for `GET /api/radio/stations`, restoring clients that had not yet migrated to the new route.
- **Recommendation cache keyed by prompt and catalog version.** The AI recommender cache key now includes a `PromptVersion` constant and the current catalog revision. Prompt changes can be rolled in by bumping the constant; calling `POST /api/catalog/flush` immediately invalidates stale AI responses instead of waiting for the 60-minute TTL.
- **Unknown AI mix IDs skipped.** If the AI returns a mix ID that is no longer in the catalog (e.g. deleted between request and response), that result is silently dropped rather than throwing a `KeyNotFoundException` and returning 500.
- **Startup validation for required configuration.** Missing `OpenAI:ApiKey`, `OpenAI:Model`, `Azure:BlobCatalog:ContainerName`, `Azure:BlobCatalog:BlobName`, and the ConnectionString/ServiceEndpoint requirement are now enforced at host startup via `ValidateOnStart`, so a misconfigured deploy fails immediately with a clear message rather than 500 on the first request.
- **Azure SDK clients reused across requests.** `DefaultAzureCredential`, `BlobContainerClient`, and `LogsQueryClient` are now constructed once per process (singleton) instead of per request, eliminating redundant AAD/MSI token acquisitions and socket churn.
- **Tracklist `\r`-only line ending fix.** Descriptions using bare carriage-return line endings (legacy clients) now parse tracklists correctly. Marker detection and line-ending normalisation are unified in a single helper shared by both `MixDescriptionParser` and `TracklistExtractor`.
- **Blob repository interfaces moved to Core.Contracts.** `IBlobMixCatalogueRepository` and `IMoodWeightEnrichmentRepository` relocated from the Azure infrastructure namespace into `Changsta.Ai.Core.Contracts.Catalogue`, correcting the dependency direction.
- **OpenTelemetry advisory resolved.** Bumped `Azure.Monitor.OpenTelemetry.AspNetCore` from 1.4.0 to 1.5.0, clearing GHSA-g94r-2vxg-569j (NU1902) against `OpenTelemetry.Api` 1.14.0. CI vulnerability gate is now a hard failure.
- **Dependabot enabled.** Weekly NuGet and GitHub Actions updates configured with grouped PRs for `Microsoft.Extensions.*`, `Azure.*`, `OpenTelemetry.*`, and the test toolchain.

## v1.41

- **Radio schedule now indexed in Europe/London.** `GET /api/radio/stations` now returns `timezone: "Europe/London"`, with `scheduleDate`, `currentHour`, and each slot's `hour` keyed to London local time (handles BST/GMT automatically). Previously these were UTC-indexed, which caused the schedule to misalign with the UK listener clock. `generatedAtUtc` remains a UTC ISO timestamp.

## v1.40

- **Genre alias normalisation.** `deep-house` is merged into `house` in the station genres response. Mix counts from both are combined for sort ordering. Scheduler internals unchanged.
- **Genre sort by mix count.** Station `genres` array is now ordered by descending mix count in the current catalogue.

## v1.39

- **Station strapline field.** Each station in the radio API response now includes a `strapline` string (e.g. `"For the Breaks Headz"`).
- **Station genres field.** Each station now exposes its programmed `genres` string array, sourced directly from the scheduler definitions.

## v1.38

- **Station slug field.** Each station in the radio API response now includes a `slug` property (`crucial-fm`, `origin-fm`, `killa-fm`) for use in URLs and routing.
- **Internal NowSpinning rename.** Internal `NowSpinning` namespace and `NowSpinningMixMapper` class renamed to `Radio`. No API contract changes.

## v1.37

- **Radio mix intro text.** `RadioMixVm` now includes an optional `intro` field, sourced from the mix's `Intro` property. Exposed through all radio station endpoints.

## v1.36

- **Station rename.** Renamed radio station "Crucial" to "Crucial FM".

## v1.35

- **Station rename.** Updated radio station IDs and names: `touchdown-fm` → `140` (Crucial), `deep-signal-fm` → `4x4` (Origin FM), `jungle-pressure` → `170` (Killa FM). Frequencies, descriptions, genres, and schedule data unchanged.

## v1.34

- **Radio stations API.** Replaced the Now Spinning endpoints with a multi-station radio schedule API. `GET /api/catalog/radio/stations` returns the full schedule across all stations; each station owns a genre cluster with BPM offsets and energy thresholds. The scheduler builds per-station hour slots using a slot scorer that applies energy auditing and clustering penalties. A schedule validator enforces all scheduling rules before the response is returned. Stations that cannot produce a valid schedule return 503.
- **Station-relative BPM and energy scoring.** Slot selection uses station-anchored BPM ranges and an energy audit pass to penalise consecutive high-energy or low-energy clusters, ensuring each station's schedule has audible dynamics.
- **Threshold fallback.** When no mix clears the primary energy threshold, the scheduler relaxes to a fallback threshold rather than failing, preventing empty slots on sparse catalogs.

## v1.33

- **Related mix scoring improvements.** Genre weight raised (6 → 10) to act as a firmer anchor. BPM matching is now graduated (tight < 3 BPM diff = +3, loose < 8 BPM = +2, range overlap = +1) instead of a flat +1 binary. Warmth proximity scoring added (+2 for delta < 0.2, +1 for delta < 0.5) using the existing `Warmth` field that was previously unused.

## v1.32

- **Weekly mix rotation guarantee.** The radio slot picker now uses a week-seeded Fisher-Yates shuffle so each day of a Unix week maps to a distinct pool position. Within any 7-day window falling in the same week, the same mix will not repeat. The week resets to a fresh shuffle each Sunday-aligned Unix week boundary.

## v1.31

- **Day-based radio rotation.** The seeded pick for each slot now advances once per calendar day instead of once per hour, ensuring mixes cycle across the full pool day-to-day and avoiding repeated surfacing of the same mixes on consecutive days.

## v1.30

- **Rename Now Spinning routes to Radio.** `GET /api/catalog/now-spinning` is now `GET /api/catalog/radio` and `GET /api/catalog/now-spinning/program` is now `GET /api/catalog/radio/program`.
- **Mix catalog total count header.** `GET /api/catalog/mixes` now returns `X-Total-Count` response header containing the total number of matching mixes before pagination.

## v1.29

- **Now Spinning image URL.** `GET /api/catalog/now-spinning` and `GET /api/catalog/now-spinning/program` now include `imageUrl` in each mix response, sourced from the SoundCloud artwork URL stored in the catalog.

## v1.28

- **Remove skip from Now Spinning endpoints.** Removed the `skip` query parameter and `skipsIgnored` response field from both `GET /api/catalog/now-spinning` and `GET /api/catalog/now-spinning/program`. Skip was a recommendation-style concept that conflicted with the broadcast-schedule model of these endpoints; the seeded hourly pick already provides deterministic, repeatable selection without per-user state.

## v1.27

- **Now Spinning program endpoint.** New `GET /api/catalog/now-spinning/program` returns all five mood lanes (default, darker, warmer, slower, faster) in a single call. Now-playing picks are guaranteed unique across lanes via a shared exclusion set drawn in shuffled order per UTC hour. Response is cached in-memory until the next hour boundary.
- **Refactor: shared draw and mapping helpers.** Extracted `NowSpinningDrawer` and `NowSpinningMixMapper` to eliminate duplicated logic between the two Now Spinning use cases and controllers.

## v1.26

- **Now Spinning mood lane uniqueness.** Each `moodLean` value (`darker`, `warmer`, `slower`, `faster`) now produces a deterministically distinct mix selection per hour. Mood lean is factored into the seeded pick so different mood lanes never collide on the same mix at the same time slot.

## v1.25

- **Now Spinning endpoint.** New `GET /api/catalog/now-spinning` returns one pre-scored mix for the current time slot plus a configurable schedule of upcoming slots. Scoring assigns every mix to one of 24 pools (6 time slots × 4 day buckets) based on BPM, warmth, and energy. Pick is seeded by UTC hour + skip list so all listeners in the same state hear the same mix. Supports `moodLean` filtering (`darker`, `warmer`, `slower`, `faster`), `skip` exclusions, and `utcOffsetMinutes` for local time resolution. Graceful fallback: ignores skip → ignores lean → adjacent slot → 503.

## v1.24

- **Fix: query-word mood anchors no longer drop mixes.** The AI prompt now explicitly forbids copying words from the user query into `why` anchors (rule 10c). Mixes are no longer silently dropped when the model fabricates a mood like `driving` from the user's query text. The validator remains strict — anchors must come verbatim from the MIX block's structured fields. Adds a regression test covering a query-derived anchor absent from the mix's moods list.

## v1.23

- **AI mood weight enrichment.** After RSS parse and catalog merge, unknown mood tags are automatically scored by AI in a single batch call using all existing weights as context, ensuring scores are relative to the established -2.0 to +2.0 scale. Results are persisted to a blob sidecar (`mood_weights_enriched.json`) and merged at runtime with the human-curated baseline. No AI call is made if all moods are already known.
- **Expanded mood weight baseline.** 34 new mood tags promoted from AI enrichment into `mood_weights.json`: `abstract`, `bass heavy`, `bassline`, `bouncy`, `breakbeat heritage`, `carnival`, `chaotic`, `cheeky`, `chunky`, `club`, `crate digger`, `emotive`, `ethereal`, `feel good`, `focused`, `future-facing`, `glowing`, `introspective`, `late night`, `minimal`, `moody`, `nostalgic`, `progressive`, `punchy`, `raw`, `rebellious`, `reflective`, `skippy`, `sound system`, `sunlit`, `urban`, `urgent`, `vocal`, `warped`.

## v1.22

- **Warmth scoring.** Each mix now carries a `warmth` score in [-1, 1] computed from mood weights (configurable via `config/mood_weights.json`) plus an energy nudge (high → colder, low → warmer). Scores are persisted to the blob catalog and recomputed on flush when weights or moods change.
- **Compass endpoint.** New `GET /api/catalog/compass` returns all mixes that have a warmth score as a slim `CompassEntry` array (slug, title, URL, image, genre, energy, BPM, warmth, moods, publishedAt). Response includes `Cache-Control: max-age=3600, public`. Intended for mood-based browsing and visualisation.

## v1.21

- **Duplicate recommendation mix ID fix.** `AiRecommendationResponseValidator` now deduplicates mix IDs returned by the AI before validation, preventing duplicate entries from surfacing in recommendation results.

## v1.20

- **Diagnostics error insights endpoint.** New `GET /api/diagnostics/errors?hours={n}` endpoint (Bearer-authenticated, same secret as catalog flush) queries App Insights via Log Analytics and returns recent exception summaries. `hours` accepts 1–168 (default 24). Infra: App Service identity granted Log Analytics Reader role; `Azure__LogAnalytics__WorkspaceId` wired via Bicep.

## v1.19

- **Mix titles autocomplete endpoint.** New read-only `GET /api/catalog/mixes/titles` endpoint returns a flat array of `{ title, slug }` objects for all catalog mixes, sorted newest-first. Intended for lightweight autocomplete and client-side search. No auth required. Response includes `Cache-Control: max-age=3600, public`.

## v1.18

- **Mix deletion by slug.** `DELETE /api/catalog/mixes?slug=<slug>` now matches by the SoundCloud URL slug (e.g. `jungle-session-1`) rather than the full RSS GUID, avoiding URL encoding issues with special characters in route parameters.

## v1.17

- **Mix deletion endpoint.** New `DELETE /api/catalog/mixes/{id}` endpoint (Bearer-authenticated, same secret as catalog flush) removes a mix from the blob catalog by its stable RSS GUID. On success the cache is invalidated and rewarmed immediately — no separate flush needed. Returns 204 on success, 404 if no mix with that ID exists. Intended for manual curation when a mix is removed from SoundCloud and needs to be purged from the catalog without waiting for a full data migration.

## v1.16

- **OpenAI recommender responsibilities split.** `OpenAiMixRecommender` now focuses on orchestration, with query analysis, prompt construction, and AI response validation moved into dedicated internal components.
- **Release history moved out of the README.** Version notes now live in `CHANGELOG.md`, keeping the README focused on current project usage and behaviour.
- **Release workflow documented.** `CLAUDE.md` now defines the `release this version` flow for changelog updates, develop/main promotion, tagging, QA/Prod deployment, and GitHub release creation.

## v1.15

- **Tracklist preserved when RSS artist/title fields are swapped.** Legacy blob entries matched by tracklist during a permalink migration now tolerate artist and title fields appearing in reversed order in the RSS feed. The blob tracklist is also kept when a schema sync would have overwritten it with swapped entries, avoiding silent corruption of track attribution.

## v1.14

- **Permalink change handling.** When a SoundCloud mix URL changes, the catalog now detects the same track by its stable SoundCloud ID (`tag:soundcloud,2010:tracks/{id}`), transfers all computed metadata (genre, energy, BPM, moods, related mixes) to the new URL, and removes the orphaned old URL from the blob catalog. Previously the old URL would accumulate as dead weight and the new URL would lose all computed data.
- **Smart quote fix in schema parser.** The `[changsta:mix:v1 {...}]` JSON block parser now normalises Unicode curly quotes (`“`/`”`) to straight quotes before parsing. Fixes schema extraction failures when SoundCloud's description editor auto-converts quotation marks.

## v1.13

- **Mix detail by slug.** New endpoint `GET /api/catalog/mixes/{slug}` returns the full mix object for a given SoundCloud URL slug (e.g. `GET /api/catalog/mixes/fault-lines`). The slug is the last path segment of the mix's SoundCloud permalink — no transformation needed. Returns 404 if no matching mix is found. Served from the same 24-hour memory cache as all other catalog endpoints.

## v1.12

- **Related mixes on every catalog item.** Each mix returned by `GET /api/catalog/mixes` and `GET /api/catalog/artists/{name}/mixes` now includes a `relatedMixes` array of up to 6 slim references (title, URL, artwork URL), pre-computed and ranked by relevance. Scoring uses shared exact tracks (+15 each), shared tracklist artists (+8 each), same genre (+6), same energy (+3), shared moods (+2 each), and BPM range overlap (+1). Ties are broken by most recently published. Results are computed once at cache flush time, persisted to the blob catalog, and served from the 24-hour memory cache at zero read cost.

## v1.11

- **Live schema sync on cache flush.** Editing the `[changsta:mix:v1 {...}]` JSON block in a SoundCloud mix description and calling `POST /api/catalog/flush` now propagates the updated genre, energy, BPM, moods, and tracklist into the blob-backed catalog. Sync only fires when the description has changed and the updated description contains a valid schema block — mixes without the schema tag are unaffected.
- **Recommendation catalog expanded to 200 mixes.** The AI recommender now receives up to 200 catalog mixes (was 50), consistent with all other catalog endpoints. The recommender's own 100-mix prompt cap still applies, so token count is unchanged.
- **Tech house genre aliases added.** `tech house` and `tech-house` now normalise to `techno` in the genre normaliser, matching the existing alias table used in recommendation filtering.
- **AI response contract tightened.** `title` and `url` fields removed from the allowed AI response schema — the server always resolves these from the catalog. Any AI response containing these fields is now rejected rather than silently ignored, eliminating wasted tokens.
- **CORS fix for catalog flush.** Browser clients can now send `Authorization: Bearer` headers to `POST /api/catalog/flush` without hitting a CORS preflight failure.

## v1.10

- **Canonical genre normalization.** Catalogue sync now normalizes overlapping genre aliases such as `breaks`, `uk-bass`, `ukbass`, `deep house`, `drum and bass`, and `garage` into one canonical genre value before mixes are cached, stored, indexed, or returned.
- **Cleaner genre endpoints and filters.** `GET /api/catalog/genres`, catalogue grouping, mix filtering, track summaries, and recommendation genre filtering now use the same reusable normalizer, so aliases resolve consistently across API responses.
- **Legacy catalogue cleanup on sync.** Existing blob-backed catalogue entries are normalized during sync and written back when needed, while unknown genres are preserved in lowercase form and logged once per sync run for future mapping updates.

## v1.9

- **Legacy RSS metadata hydration.** SoundCloud RSS items without a `[changsta:mix:v1 ...]` schema block are now still read for metadata, allowing older mixes to pick up live title, description, duration, artwork, and publish-date updates.
- **Safe cover-art backfill.** Metadata-only RSS rows can refresh matching existing blob catalogue entries without being added as new uncurated catalogue mixes.
- **Cache flush improvements.** Flushing the catalogue cache now backfills cover URLs for legacy mixes that pre-date structured JSON metadata, while preserving curated genre, energy, BPM, moods, and tracklist data.

## v1.8

- **Lightweight artist name endpoint.** `GET /api/catalog/artists` now returns a single unpaginated response with all artist names sorted alphabetically — `{ "artists": ["Anu", "Bicep", ...] }`. No track data, no pagination params. Optimised for autocomplete use cases.

## v1.7

- **RSS duration and artwork ingestion.** SoundCloud RSS processing now captures `itunes:duration` and `itunes:image` for each mix and stores them in the blob-backed catalogue cache as `duration` and `imageUrl`.
- **Blob cache metadata refresh.** Existing cached mixes are refreshed with live RSS title, description, publish date, duration, and artwork metadata while preserving curated genre, energy, BPM, moods, and tracklist data.
- **Hydrated mix responses.** Mix catalogue responses and recommendation results now include `duration` and `imageUrl`, so consumers can render richer mix cards and detail views without extra lookups.

## v1.6

- **Permanent catalog cache.** All catalog endpoints are now served from an in-memory cache with no fixed TTL — data is always fast, never stale from a user's perspective.
- **Push-based cache invalidation.** A new `POST /api/catalog/flush` endpoint (Bearer token protected) lets an external cron job invalidate and immediately re-warm the cache the moment a new mix is uploaded to SoundCloud. Changsta.com always sees fresh data without paying the RSS + blob fetch cost on user requests.
- **Cache warm-up on startup.** The catalog is pre-loaded when the API process starts, so the first request after a deploy or restart is served instantly rather than cold.
- **24-hour fallback TTL.** If the flush endpoint is never called, the cache self-refreshes after 24 hours as a safety net.

## v1.5

- **Model switched to `gpt-4.1-mini`.** Default OpenAI model updated for better cost/quality balance on recommendation generation.
- **Simplified AI response contract.** `promptId` removed from the AI response — the server controls prompt versioning internally, reducing token overhead and ambiguity in the model output.
- **Tighter evidence matching.** Anchor validation is now stricter, reducing false-positive `why` matches where a quoted string appeared in an unrelated field.
- **Reduced prompt payload.** Per-mix metadata sent to the model is trimmed to evidence-relevant fields only, lowering token count per request.
- **Faster retries.** Exponential backoff delays tuned down — failed AI calls now recover noticeably faster on the second and third attempt.

## v1.4

- **Genre filter on `GET /api/catalog/mixes`.** Pass `?genre=dnb` (or any genre slug) to filter the mixes list to a single genre.
- **New `GET /api/catalog/genres` endpoint.** Returns a sorted, deduplicated, normalised list of all genres in the catalogue. Genre aliases (`deephouse → deep-house`) are applied consistently.
- **Larger catalog page sizes.** Maximum `pageSize` increased across all catalog endpoints, letting consumers retrieve more results per request.
