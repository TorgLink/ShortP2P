# TRL-97 — Group attachment limits + client auto-compress offer

## Scope (scaffold)

- Query current per-group `AttachmentPolicy` (toggles + max sizes) from Actual State:
  `IGroupAttachmentPolicyQuery.GetAttachmentPolicyAsync`.
- Before send: `GroupAttachmentCompressPlanner.Plan` → type disabled / ok / needs compress-to-fit.
- Compression **level/quality is chosen automatically** (e.g. `SuggestedJpegQuality`); the UI dialog only confirms or cancels (no manual knobs).

## Out of scope (later subtasks)

- Full re-encode pipeline (codecs, quality ladders, progress UI).
- Binding the UI chat attach path to these APIs end-to-end.

## Ticket

https://botticelli.youtrack.cloud/issue/TRL-97
