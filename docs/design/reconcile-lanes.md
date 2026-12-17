# Approach and lane reconciliation

Updated December 17, 2026. This document describes the location-editor workflow. For count collection, report timezone handling, and source limitations, see [TMC source data flows](tmc-source-data-flows.md).

## Device capabilities

The location toolbar has one **Reconcile Approaches** action. Controller-event approach reconciliation and the shared approach and detector editors remain available at locations without a compatible camera.

The editor calls `GET /api/v1/LaneReconciliation/capabilities/{locationId}` in Report API to discover active devices and their saved decoder selections. The **Lanes** tab is available when a configured decoder can supply lane evidence for a device. **Get Zones** is available when at least one of those devices also has a unique compatible zone provider. Capability discovery uses saved configuration and does not contact the device. Camera TMC reporting and manual test downloads retain their own feature settings.

Opening the combined dialog compares approaches and lanes together. **Compare** runs both again. Reading the cameras can be slow, so the **Lanes** tab stays locked until that comparison finishes while the approach report remains usable. The tab then shows the number of findings, a check when there are none, or a warning when the comparison failed. If a location has more than one supported decoder, lane comparison starts once a decoder is chosen. Closing through Escape, the backdrop, or Close is blocked while approaches are compared. Closing the dialog or changing the date cancels a running lane comparison. Edits to the configuration or lane inputs recheck the findings against the same camera reading, and lane actions stay disabled until that recheck finishes.

## Approach reconciliation

Config API zone retrieval and Sync Location require location-configuration edit permission. Saved-device zone inventory uses the provider interface. The built-in provider supports Econolite Vision FIR and AI cameras with numeric identifiers. Provider and connection failures are shown in the lane review.

`SignalTemplateService` reads Indiana events from yesterday's local midnight through the current server time. It compares the current location configuration; the comparison itself does not save changes. These event sets establish observed assignments:

| Evidence | Codes | Interpretation |
|---|---|---|
| Regular vehicle phase | 1, 8, 11 | Protected/permissive phase-number namespace |
| Vehicle overlap | 61-64 | Separate overlap-number namespace |
| Pedestrian phase | 21-23 | Regular pedestrian phase |
| Pedestrian overlap | 67-69 | Separate pedestrian overlap |
| Detector activity | 82 | Detector channel |
| FYA | 32, 33 | Manual left-turn configuration warning, with observed identifiers |

Off/Dark events 65, 66, and 70 do not establish an active overlap. Event 90 does not establish a pedestrian phase. Identical phase and overlap numbers do not imply the same output; each configured assignment uses its own overlap flag. FYA evidence never automatically converts a protected assignment into a permissive one or establishes the controller's mapping.

Each configured protected, permissive, and pedestrian assignment is checked independently. Another observed assignment or detector may retain an approach while one of its assignments is missing. Missing observations are evidence for review, not proof that a configured movement is absent in the field.

When `PedsAre1to1` is enabled, reconciliation skips pedestrian phase and pedestrian overlap findings. Pedestrian events can still establish that an approach is in use. For that check, a null pedestrian phase inherits the protected phase when both assignments are regular phases. With one-to-one mode off, unconfigured pedestrian phases and overlaps produce crosswalk-review warnings.

### Review and editing

- **Found** separates Phases, Overlaps, and Detector Channels. New phases/overlaps use the shared approach editor. An overlap can be added to a new approach or an available assignment on an existing approach; existing assignments are not silently overwritten.
- A new detector must belong to an approach. The shared detector editor exposes its properties before adding the draft.
- **Not Found** shows the existing approach editor and missing assignments together. Removing an assignment retains the approach and detectors only if a protected or permissive vehicle assignment remains. Removing protected sets its number to `0`; removing permissive or pedestrian sets it to null. The corresponding overlap flag is cleared. Bulk removal enforces the same constraint.
- Each configured detector under a flagged approach shows the Config API's recorded activation count for the comparison period. A detector can be active even when that approach's phase was unobserved. Reassigning a detector saves it to another existing approach in the same location version while preserving its ID, channel, and settings. Individual deletion and whole-approach deletion take effect on confirmation. The whole-approach confirmation includes detectors with recorded activity.
- **Delete entire approach** is a separately confirmed action and also deletes its detectors. Removing the last vehicle assignment is not offered as a way to leave an invalid approach.
- Phase/overlap edits and additions are staged in the location editor and require saving. Existing detector and whole-approach deletion use the existing immediate API deletion paths; they are not merely draft removals. The confirmation distinguishes detector deletion from staged assignment changes. In the scenario tool all actions affect mock state only.

## Lane reconciliation

The current location includes any template applied at creation. Compare Lanes uses the same device configuration decoder list as the TMC report and offers decoders that support lane evidence. Config API independently selects a zone provider using the saved device hardware. `VisionCameraAPI` supplies evidence, and `VisionDeviceZoneProvider` supplies configuration.

After reading those sources, the editor sends its current detector draft, inventory, counts, threshold, and optional reference to the Web UI server's lane reconciliation endpoint. The server returns findings, template explanations, and proposed channel defaults. The browser displays the response and stages each confirmed change. Selecting a different template, changing the minimum count, or editing an approach or detector reuses the evidence from the current comparison.

The optional **Reference template location** provides context beside each finding. An addition or reassignment appears as a recommendation when the template supports the exact zone, approach, lane, and movements. Other proposed changes appear for manual review. A same-channel template entry with a different zone name is shown for reference. Selecting a template does not edit either location.

Use the optional per-device `LaneMonitoringZones` property to enter a comma-separated list of exact camera zone names used exclusively for monitoring. Lane review shows their observed counts and skips detector edits for those zones.

1. Choose a supported decoder and reconciliation date. The shared date defaults to yesterday. Lane comparison uses the full day in the location’s time, 15-minute bins, and a minimum count of **5** for unassigned movements.
2. Send `locationId`, `locationIdentifier`, `deviceIds`, `decoder`, `start`, `end`, and `binSize` to `POST /api/v1/LaneReconciliation/evidence` in Report API. Use the saved version being edited even when the counts predate it. The response contains `zoneEvidence`, `warnings`, and `sourceDeviceIds`. Those IDs identify the devices whose inventories must be read after resolving physical-camera aliases, including devices returning no bins.
3. Read complete zone names through the existing **Get Zones** API for those devices. Compare exact zone names with active configured detectors above channel 64. No automatic change is inferred from an unavailable or ambiguous inventory.
4. Open a recommendation or warning action to review its detector form. For a new detector, review the prefilled channel, approach, and settings. Channels must be unique and above 64, and disabled entries still occupy their channels.
5. Confirm the form to stage that change. A split stages its related detector entries together. Save the affected approaches to persist the configuration.

### Recommendations and safeguards

| Situation | Behavior |
|---|---|
| Through and a turn share a camera zone | Offer separate movement entries sharing the zone, physical lane number, and copied detector settings. Preview the original entry's movement change before applying. |
| A zone has one configured lane movement, which falls below the minimum, while an unassigned movement meets it | Show both counts and their shares of the zone total. Open the existing detector for manual verification of the zone and permitted movement. |
| Through exists; Left and Right are both missing | Offer two independent additions, each with its own channel. |
| Combined TR/TL/LTR entry | Offer an explicit split. Splitting preserves configured movements even if unobserved. |
| Configured movement has zero counts | Attach an optional removal to its verification warning. Removal narrows the existing entry without adding detectors; removing Right from LTR leaves TL. |
| Removing Through would leave combined Left/Right | No LR movement type exists. Warn to review/split first rather than create an invalid entry. |
| Known zone has no bin evidence | Offer optional removal for a named vehicle entry, with a warning. A zero-bin row is treated as missing evidence. |
| Configured zone is absent from inventory | Warn; absence alone does not offer deletion. |
| Missing turn has a unique existing entry on the same approach and physical lane, but its zone is absent | Offer a zone change instead of an extra detector, subject to the coverage guard below. Channel and other detector settings remain intact. |
| Multiple candidate detectors or destination zones | Warn for manual verification; do not guess a reassignment or add a duplicate turn entry. |
| Repeated movement on distinct camera zones | Keep entries separate; no overlap warning solely because both are Through, Left, or Right. |
| Overlapping movement assignments on the same zone | Warn about potential double counting and suppress movement recommendations for that zone. |

A zone repair is permitted only when every device returned for the location is covered by the selected decoder's device IDs. This includes devices without a configured TMC decoder. Detectors do not record device ownership, so an uncovered device could own the apparently missing zone. In that case the potential repair or addition becomes a manual ownership warning.

Channels 1-64 are excluded from lane matching and recommendations. Zones used only on those channels are not reported as unused. This exclusion belongs to camera lane reconciliation; controller-event approach reconciliation still checks detector activity.

Unused named inventory zones offer **Add Detector**, independently of count thresholds and warnings on other zones or source reads. The detector editor uses a unique matching template entry when available. Otherwise it proposes an unused channel above 64. A matching zone with a different movement can supply the approach and lane details, while the draft uses the movement from the finding. Staging refreshes the remaining findings using the same camera counts.

Source-read warnings suppress all lane recommendations for that run. An incomplete inventory blocks matching changes because another device might own the same name. Duplicate names across devices or multiple zone IDs with the same name require verification. Unnamed evidence remains separate by zone ID and is displayed as `Unnamed zone <ID>`; that label is never used as a configured zone name. Negative-count errors identify the camera/device.

Counts do not establish permitted turns, physical lane geometry, protected/permissive operation, or complete collection. Low-volume movements, zero counts, and missing bins require review. A matching total is not proof of correct camera alignment. Multiple physical lanes sharing a zone require additional verification before assigning an unrepresented movement.

Finding percentages use the sum of Through, Left, and Right observations for that zone and comparison period. Camera chart CSVs can merge direction totals across zones and omit some zone layers. Use the reconciliation response's per-device zone evidence for a complete lane replay. A chart export can support a focused replay of exact zone labels that can be matched to a camera inventory.

## Decoder contract and reuse

Clients that previously sent `reconcileLanes=true` to the TMC report endpoint must use the evidence endpoint. The lane service always requests device evidence. Chart requests still use the configuration in effect at the start of the report. Both paths share device selection, alias resolution, and decoders.

`ITurningMovementCountDecoder.SupportsLaneReconciliation` defaults to false. Supporting decoders return `TmcZoneEvidence` containing device ID, exact zone name, optional source zone ID, T/L/R totals, and distinct bin count. `DeviceCountSource` preserves evidence by device and returns selected device IDs after alias resolution; it does not aggregate lane evidence into chart approaches.

Vision lane evidence is filtered to the requested time range before grouping, but bypasses chart layer selection, closest-setback filtering, and direction/zone normalization. Get Zones reads configuration through `IDeviceZoneProvider` in Config API; Report API returns only observed count evidence. Providers are discovered at startup and selected using `CanRead(Device)`. A future device family implements this provider and a report decoder with lane-evidence capability; no frontend adapter or vendor allowlist is required. Missing or ambiguous providers block inventory-based recommendations. The legacy Get Zones request remains available for unsaved editor settings. The lane feature reuses report, inventory, and configuration APIs without changing collection/import behavior.

## Scenarios, tests, and code references

The standalone scenario mock tool is preserved on branch `feature/scenario-mock-tool`. This branch retains automated mocks in `Atspm/WebUI/e2e/fixtures` for testing the regular location page. Approach fixture responses are checked against the real backend. Mocks do not validate real camera geometry or traffic.

Tests cover device capability discovery, zone inventory, phase and overlap matching, FYA and pedestrian warnings, movement edits, shared-zone repair, source failures, and preserving review state across tabs. Playwright tests exercise the regular location page with mocked HTTP responses. Test commands and fixture regeneration instructions are in the [WebUI E2E README](../../Atspm/WebUI/e2e/README.md).

- [Approach comparison](../../Atspm/ConfigApi/Services/SignalTemplateService.cs)
- [Combined dialog](../../Atspm/WebUI/src/features/locations/components/ReconcileLanes/ReconcileConfigurationButton.tsx)
- [Lane request and review panel](../../Atspm/WebUI/src/features/locations/components/ReconcileLanes/LaneDialog.tsx)
- [Lane matching and staging](../../Atspm/WebUI/src/features/locations/components/ReconcileLanes/reconcileLanes.ts)
- [Approach review view](../../Atspm/WebUI/src/features/locations/components/ApproachesReconcilationReport/ApproachesReconciliationView.tsx)
- [Missing-assignment actions](../../Atspm/WebUI/src/features/locations/components/ApproachesReconcilationReport/NotFoundSection.tsx)

Manual warning actions also allow editing or removing existing detectors for overlapping movement assignments and missing configured zones. Missing lane numbers or unknown movement/lane types open the shared editor. Low-count unassigned movements and ambiguous physical-lane assignments allow an explicit addition with approach/lane selection. These are user-directed draft changes, not automatic recommendations; each action invalidates the old comparison. Removal preserves the saved baseline until Save, and Reset restores it. The LTR-without-Through case remains unchanged.
