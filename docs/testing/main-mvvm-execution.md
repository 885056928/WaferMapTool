# Main MVVM implementation record

Date: 2026-09-24. Execution: sequential, current task, existing feature/wafer-map-tool worktree.

## Commits and checks

| Step | Commit | Result at completion |
| --- | --- | --- |
| Preserve previous fixes | 30e99ae | Boundary 22, Export 5, Release build |
| Commands and operation state | a1bdcbd | MVVM 4 |
| Dialog services and view models | 262b324 | MVVM 6, Export 5 |
| Map presenter | 6e58989 | MVVM 7 |
| Configuration and statistics | b765c8c | MVVM 11 |
| Editing and search | f5141b4 | MVVM 13 |
| File and close workflows | 2d63bff | MVVM 17 |
| Asynchronous export orchestration | 299b74d | MVVM 20, Export 5 |
| XAML, window, dialogs, App composition | b2ecdc9 | MVVM 23, Boundary 22, Export 5 |
| Documentation and final verification | final migration commit | 50 regression cases plus 2 isolated sample smoke processes |

Release solution build: zero errors, six pre-existing NU1701 warnings. WPF binding trace had no warning/error while every main-window tab was realized. WpfEditCommitter lives in Services beside its interface; the plan's Presentation path does not affect its view-only responsibility. The production solution still contains Main and WaferMap only.

## Decisions made during implementation

1. Used PowerShell equivalents for skill bookkeeping because Bash scripts were unavailable. Cost if wrong: missing execution bookkeeping.
2. Acquired a confirmation lease before committing pending input, but kept content enabled until the commit completed. Cost if wrong: lost pending edits; actual-grid immediate-export test covers the boundary.
3. Kept bound rule drafts stable while the session replaces rule collections; copied drafts into current session rows on commit and rebound on external refresh. Cost if wrong: stale synchronization; row lifecycle and actual-editor tests cover this.
4. The reviewer excluded pending documentation/smoke changes; the executor checked those against actual process results. Cost if wrong: inaccurate verification claims.
5. Preserved baseline search results after cell edits; users rerun Search to refresh matches. Cost if wrong: stale match navigation until a new search.
6. Kept PNG tiling and cancellation outside this structural migration, as approved. Cost if wrong: uncancellable, memory-intensive large exports remain.

## Independent review

A fresh read-only reviewer inspected 30e99ae..b2ecdc9, the approved design/plan, and the decision ledger. No Critical or Important findings. No additional reviewer or implementation agents were used for this sequential migration.

Deferred minor: successful profile import no longer displays the previous success/active-profile notification. Import still succeeds and the selected profile updates. Restore that informational message in a follow-up if desired.

Keyboard focus routing and actual-grid immediate-save have less integration coverage than immediate-export. Full native GUI and visual checks remain as recorded in [the checklist](main-mvvm-smoke-checklist.md). No merge or push was performed.
