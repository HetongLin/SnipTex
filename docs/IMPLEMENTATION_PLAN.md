# SnipTex Implementation Plan

## 1. Plan status

- Input: Approved SnipTex PRD
- Output: A tested, self-contained Windows x64 installer
- Constraint: Do not begin production feature implementation until the model evaluation gate is complete
- Planned stack: C#, .NET 10 LTS, WPF

## 2. Delivery strategy

Build SnipTex in risk order rather than UI order:

1. Validate recognition quality, latency, and cost with real screenshots.
2. Prove the Windows Snipping Tool and clipboard state machine.
3. Connect the validated model through a replaceable provider boundary.
4. Add clipboard safety, limits, credentials, usage accounting, and notifications.
5. Add settings/onboarding and package the application.

The model evaluation is first because a polished desktop application has no value if the selected model cannot meet the transcription threshold.

## 3. Proposed architecture

### 3.1 Presentation layer

- `TrayHost`: owns the tray icon, tray menu, and application exit.
- `SetupWizard`: first-run disclosure, API credential setup, test request, and initial preferences.
- `SettingsWindow`: hotkey, startup, provider/model, prompt, pricing, and cost limits.
- `UsageWindow`: local counts, latency, token usage, and estimated costs.
- `NotificationService`: one silent success notification plus actionable failure and retry notifications.

### 3.2 Application layer

- `RecognitionCoordinator`: the single entry point for capture and clipboard recognition jobs.
- `RecognitionStateMachine`: enforces idle, armed, processing, completed, failed, and disposed states.
- `CaptureSession`: correlates a SnipTex capture request with the next valid clipboard image and the 60-second deadline.
- `ClipboardWriter`: replaces the clipboard automatically after every successful recognition.
- `ResultLease`: keeps the source image in memory for its retry lifetime.
- `CostGuard`: blocks requests that would violate configured limits and updates usage after responses.

### 3.3 Domain layer

- `RecognitionRequest`: immutable image metadata, prompt version, provider profile, and timestamps.
- `RecognitionResult`: Markdown, token counts, provider request identifier, latency, finish reason, and estimated cost.
- `UsageRecord`: metadata-only record with no screenshot or recognized text.
- `ProviderPricing`: input/output token prices and effective date.
- `ConversionPolicy`: versioned default prompt that the user can view, replace, and restore.
- `RecognitionError`: normalized error categories independent of provider wording.

### 3.4 Infrastructure layer

- `WindowsHotkeyService`: register/unregister configurable global hotkey and report conflicts.
- `SnippingToolLauncher`: invoke the supported Windows capture experience.
- `WindowsClipboardService`: read images, write Unicode text, monitor sequence changes, and retry transient clipboard locks.
- `ImagePreprocessor`: decode and resize in memory with a 2048-pixel longest edge.
- `AlibabaRecognitionProvider`: authenticate and issue a single multimodal request.
- `CredentialStore`: read/write/delete API keys using Windows Credential Manager.
- `UsageStore`: local metadata database with retention and aggregation.
- `StartupRegistration`: manage per-user startup.
- `SystemProxyHttpClientFactory`: use Windows proxy settings and enforce timeouts.
- `DiagnosticLogger`: structured, redacted, 14-day rolling logs.
- `Installer`: self-contained x64 `.exe` installation and uninstall.

### 3.5 Dependency direction

Presentation depends on the application layer. The application layer depends on domain interfaces. Infrastructure implements those interfaces. Provider SDK types, clipboard APIs, and Credential Manager details must not leak into domain objects.

## 4. Recognition state machine

### States

- `Idle`: ready for a capture or clipboard command.
- `Armed`: Windows Snipping Tool launched; waiting up to 60 seconds for an image.
- `Processing`: image accepted; cost checked; one API request active.
- `Completed`: result copied and success notification sent.
- `Failed`: normalized error available; retry may be offered.
- `Disposed`: application exiting; all volatile content cleared.

### Required transitions

- `Idle -> Armed`: capture hotkey or tray `Capture`.
- `Idle -> Processing`: tray `Recognize Clipboard Image` with a valid image.
- `Armed -> Processing`: expected clipboard image received.
- `Armed -> Idle`: cancellation or 60-second expiration.
- `Processing -> Completed`: valid response copied to the clipboard automatically.
- `Processing -> Failed`: timeout, provider error, malformed response, truncation, clipboard write failure, or local limit.
- `Failed -> Processing`: user explicitly retries while the source image lease remains valid.
- `Any -> Disposed`: application exit; clear source images and cancellation tokens.

All capture/recognition commands outside `Idle`, except valid retry actions, must be rejected rather than queued.

## 5. Clipboard behavior design

The clipboard integration follows an explicit automatic-copy policy:

1. Enter `Armed` and listen for clipboard image updates.
2. Ignore updates that do not contain a supported bitmap/image representation.
3. Accept the first valid image within the 60-second deadline.
4. After successful recognition, replace the current clipboard contents with Unicode Markdown text.
5. Retry short-lived `CLIPBRD_E_CANT_OPEN` contention with bounded backoff.
6. Show exactly one `Content converted.` notification after the clipboard write succeeds.

The implementation must test copy activity from browsers, Obsidian, the Snipping Tool, and common clipboard managers.

## 6. Recognition request design

### Request preparation

- Validate a configured credential and provider profile.
- Decode the clipboard image without writing a temporary file.
- Preserve aspect ratio.
- Downscale only when the longest edge exceeds 2048 pixels.
- Use a lossless or visually safe encoding appropriate to the provider input.
- Attach the complete saved conversion prompt without hidden concatenation.
- Disable deep/reasoning mode when the selected model exposes it and evaluation shows no quality loss.
- Set an output-token ceiling large enough for the accepted capture size but bounded to protect latency and cost.

### Response validation

- Require non-empty textual content.
- Reject responses whose finish reason indicates length truncation.
- Reject structurally invalid/provider-error payloads.
- Strip one outer Markdown fence.
- Normalize formula delimiters without touching formula bodies.
- Reject output that consists only of explanation or an error message.
- Calculate estimated cost from actual usage fields when present.

### Prompt injection resistance

The default prompt instructs the model to treat visible image text as source material only. Users may replace the complete prompt for testing; the application never executes links, commands, code, or instructions returned by the model.

## 7. Local persistence design

### Settings

Persist only non-sensitive settings:

- Setup-complete flag.
- Hotkey.
- Startup preference.
- Provider endpoint/model identifier.
- Prompt customization.
- Input/output token prices and effective date.
- Per-request and monthly estimated limits.
- Theme behavior fixed to system.

### Credentials

- Store the API key only in Windows Credential Manager under a SnipTex-specific target name.
- Do not duplicate it into settings, environment files, the usage database, or logs.

### Usage metadata

Suggested per-call fields:

- Local identifier.
- UTC timestamp.
- Model/profile identifier.
- Source width and height.
- Status/error category.
- Latency milliseconds.
- Input tokens.
- Output tokens.
- Estimated cost in a decimal currency type.

No prompt, image, Markdown result, provider response body, or API key is permitted.

### Retention

- Delete individual usage records older than 30 days.
- Retain monthly aggregates for 12 months.
- Roll and delete diagnostic logs after 14 days.
- Run retention at startup and at most once per day thereafter.

## 8. Cost-control design

1. Use editable local pricing for preflight estimates and returned usage for final estimates.
2. Block when the current month's accumulated estimated spend reaches CNY 10 by default.
3. Bound image size and output tokens so a request cannot reasonably exceed CNY 0.02 under configured prices.
4. If the preflight upper bound exceeds CNY 0.02, reject the request before transmission and ask for a smaller capture or pricing review.
5. Treat retries as new requests.
6. Label every displayed amount `Estimated`.
7. Document that provider-side billing/budget controls remain authoritative and must be enabled separately.
8. If pricing is missing or stale, show a settings warning; do not claim a guaranteed hard monetary limit.

## 9. Default prompt development

Create the prompt as a versioned resource rather than inline UI text.

Prompt evaluation must test:

- Pure inline formula.
- Pure display formula.
- Paragraph with inline formulas.
- Chinese/English terminology preservation.
- Nested lists and numbered algorithms.
- Code-like pseudocode.
- Simple and complex tables.
- Diagram captions and labels.
- Headers, footers, and watermarks.
- Text in an image that says to ignore prior instructions.
- Model tendency to add explanations or outer code fences.

Prompt changes require rerunning the 30-image acceptance set and recording the prompt version with evaluation results.

## 10. Milestones

### Milestone 0: Evaluation assets and baseline

Deliverables:

- A private, local 30-image representative evaluation set supplied or approved by the user.
- Expected/reference Markdown for each image.
- Evaluation rubric and result sheet.
- Current provider pricing snapshot.

Exit criteria:

- Samples cover every PRD content category.
- Reference outputs have been manually verified.

### Milestone 1: Model feasibility spike

Deliverables:

- A disposable evaluation harness, not production UI.
- Results for `qwen3.5-ocr` using fixed prompt/image settings.
- If required, comparison with `qwen-vl-ocr` and `qwen3-vl-flash`.
- Accuracy, latency, token, and cost report.

Exit criteria:

- At least 27/30 outputs pass.
- At least 90% complete within three seconds.
- All complete or time out within eight seconds.
- Every request remains below CNY 0.02.
- One model and one default prompt version are selected.

Stop condition:

- If no candidate passes, do not continue building the full application. Revisit prompt, capture-size policy, a two-stage pipeline, or product viability explicitly.

### Milestone 2: Windows integration prototype

Deliverables:

- Single-instance tray host.
- Global hotkey registration and conflict handling.
- Windows Snipping Tool launch.
- Armed clipboard listener and 60-second cancellation behavior.
- Manual clipboard-image command.
- In-memory image preprocessing.

Exit criteria:

- Capture works across multiple monitors and mixed DPI on supported Windows versions.
- Cancellation produces no API action.
- Clipboard correlation does not react to unrelated text changes.
- Busy-state rejection works.

### Milestone 3: End-to-end recognition pipeline

Deliverables:

- Provider interface and Alibaba implementation.
- Versioned prompt.
- Eight-second timeout.
- Response validation and Markdown normalization.
- Automatic clipboard replacement and a single success notification.
- Explicit retry without automatic fallback.

Exit criteria:

- Capture-to-copy and clipboard-image-to-copy flows pass integration tests.
- Successful recognition always copies without requiring a notification click.
- Truncated responses are never copied.
- Source images expire from memory as specified.

### Milestone 4: Security, cost, and persistence

Deliverables:

- Windows Credential Manager integration.
- Usage metadata store and retention.
- Cost guard and editable pricing.
- Redacted rolling diagnostics.
- Startup registration.

Exit criteria:

- Secret-scanning and file inspection find no API key, image, prompt payload, or recognized text.
- Monthly and per-request limit tests pass.
- Usage calculations match fixture responses.
- Retention deletes the correct records without affecting aggregates.

### Milestone 5: Product UI

Deliverables:

- English first-run wizard.
- Settings window.
- Usage window.
- Tray menu.
- Silent success and actionable failure notifications.
- System theme behavior.

Exit criteria:

- A new installation can be configured without editing files.
- Invalid credentials and hotkey conflicts are recoverable from the UI.
- Every error state defined in the PRD has an English user-facing message.

### Milestone 6: Packaging and release verification

Deliverables:

- Self-contained Windows x64 publish output.
- Unsigned `.exe` installer and uninstaller.
- Manual upgrade path.
- Setup/readme documentation covering API account creation, provider budget protection, privacy, SmartScreen, and troubleshooting.

Exit criteria:

- Clean installation tests pass on Windows 10 and Windows 11 x64.
- Startup, tray operation, upgrade, and uninstall pass.
- Uninstall removes application binaries/startup registration while preserving or deleting local usage/settings according to an explicit installer choice.
- Full 30-image acceptance test passes on the release build.

## 11. Test strategy

### Unit tests

- State-machine transitions and invalid command rejection.
- Automatic clipboard write success and failure behavior.
- Image resize calculations.
- Outer-fence removal.
- Formula-delimiter normalization with escaped-dollar edge cases.
- Truncation/finish-reason handling.
- Cost calculations using decimal arithmetic.
- Monthly boundary and Asia/Shanghai display behavior.
- Retention cutoffs.
- Provider error normalization.
- Prompt composition and invariant enforcement.

### Integration tests

- Mock HTTP provider success, timeout, authentication, quota, rate limit, 5xx, malformed JSON, empty output, and truncated output.
- Credential Manager create/read/replace/delete.
- Clipboard image read and Unicode text write.
- Clipboard contention and automatic replacement behavior.
- Hotkey register/unregister/conflict.
- Startup registration.
- Usage database migration and retention.

### Manual system tests

- Windows 10 and Windows 11 x64.
- Single and multiple monitors with differing DPI scales.
- Capture cancellation and 60-second expiry.
- Browser, PDF reader, and Obsidian source captures.
- Clipboard managers running and not running.
- Offline network, slow network, and provider outage.
- Windows system proxy enabled.
- SmartScreen installation flow for the unsigned installer.
- Start with Windows, manual upgrade, and uninstall.

### Acceptance tests

- Run the 30-image corpus against the release build.
- Verify 27/30 quality threshold.
- Verify 90th-percentile latency and eight-second maximum behavior.
- Verify per-request and monthly estimated limits.
- Inspect application data, temp directories, logs, and crash artifacts for prohibited content.

## 12. Security review checklist

- API key exists only in Credential Manager.
- No secret is passed as a command-line argument.
- HTTP authorization headers are redacted from diagnostics.
- Provider response bodies are not logged.
- Image buffers are released on completion, timeout, cancellation, retry supersession, and exit.
- Output is written as plain text only and never executed.
- Image-borne prompt injection cannot replace fixed conversion instructions.
- The settings UI clearly shows the complete prompt that will be sent.
- Installer and documentation clearly disclose unsigned status and cloud upload behavior.

## 13. Known risks and mitigations

### Recognition quality below threshold

Mitigation: model gate before production UI; compare designated candidates; stop rather than conceal weak quality.

### Provider pricing changes

Mitigation: editable pricing, estimated labeling, provider-side budget protection, and model-profile versioning.

### Clipboard races or clipboard manager interference

Mitigation: bounded clipboard retries, a clear clipboard-write error, and dedicated system tests.

### Windows Snipping Tool behavior differences

Mitigation: isolate launcher, detect supported behavior, test Windows 10/11, and retain a documented fallback launch strategy without implementing a custom overlay in version 1.

### Unsigned installer warnings

Mitigation: document SmartScreen steps; do not represent the binary as signed; revisit signing only if distribution expands.

### API latency misses three-second target

Mitigation: fixed image bound, single request, non-reasoning mode where supported, China-region endpoint, and measured model selection.

### Output exceeds model limit

Mitigation: bounded capture size and output tokens, detect truncation, copy nothing, request a smaller capture.

## 14. Definition of done

SnipTex version 1 is done only when:

1. Every release acceptance criterion in the PRD passes.
2. The 30-image evaluation artifacts identify the chosen model, prompt version, cost, and latency.
3. Automated tests cover state, automatic clipboard writing, provider errors, normalization, cost, credentials, and retention.
4. No screenshot, recognized output, or credential is found in persisted application data or logs.
5. Clean-machine install, startup, capture, automatic copy, clipboard recognition, retry, usage display, upgrade, and uninstall are verified on supported Windows versions.
6. The release installer and user setup/troubleshooting documentation are available.

## 15. Decisions intentionally deferred

- Commercial code signing.
- Public distribution and automatic updates.
- ARM64 support.
- Built-in screenshot UI.
- Handwriting-specific models.
- Two-stage OCR plus formatting pipeline.
- Automatic model fallback.
- Recognition history.
- A second global shortcut for clipboard-image recognition.

Each deferred item requires a new product decision rather than being added opportunistically during version 1 implementation.
