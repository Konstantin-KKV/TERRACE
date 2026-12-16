# P8-293 · From order to kick-off

Start at **Practice → From order to kick-off**. This module requires the shared practice menu, lesson bar and separate save banks. It adds no campaign fields. The only setup action is a free saved revision in the classic seed 99 practice copy. Its three editable rows use the ordinary lower stand and workshop print format.

Select **Three stripes** under Layers, review revision 1 and compare today's crew with the minimum before paying. Follow the printed batch on the match ticket, inspect the forecast, advance to the fixture and replay the recorded deployment. Open the match report below the stand or select the same record in the archive. **Save & exit practice** returns to the start menu.

- The simulator validates custody against the receipt and artwork. A forecast must belong to this order. A match played before inspecting the forecast leads back to the original paid order.
- Only a partial result qualifies. The exact played report completes the lesson. The payment alone cannot finish it. Reduced motion keeps the recorded stand available without requiring an animation.
- Changing the order, withdrawing it or missing the fixture can make this exercise impossible. The lesson then explains how to start over. It never rewinds the campaign or forces attendance.

## Native verification

Use the repository's Godot .NET client with the script `tools/qa/phase8_study_match_route.gd`. The inherited runner creates a random private user directory and checks its path before launching. Set `TERRACE_CAPTURE_DIR` to an existing private directory for PNG evidence. Use the viewport flag together with the same Godot window resolution.

Godot 4.7.2 .NET, OpenGL compatibility renderer, dummy audio and the local 110-member development art catalog were used. Supply `--qa-draw`, `--language=ru` or `--language=en`, and the corresponding `--window-size=1280x720`, `--window-size=1920x1080` or `--window-size=2560x1440` argument after the Godot argument separator.

| Path | Russian | English |
| --- | --- | --- |
| Forecast, active replay, restored result and direct report | 1280×720, 1920×1080 | 1280×720, 2560×1440 |
| Missed forecast, reduced motion and keyboard selection in the archive with `--past-forecast --reduced --manual-archive` | 2560×1440 | 1920×1080 |

The native route uses a pointer for the workshop handoff and keyboard actions for the order, forecast and report. It checks a single debit of 72, 36 reserved and then issued card cells, two holders out of three, 24 raised cells and the persisted report ID. It verifies the SHA-256 of a separate campaign slot after each return. It resumes the paid order and completed lesson, starts a new attempt and verifies that advancing an unprepared copy earns no completion.

The focused .NET checks passed for 57 simulation and 35 persistence cases using the filter `FullyQualifiedName~StandDesignReviewTests|FullyQualifiedName~Choreography|FullyQualifiedName~WorkshopRunTests|FullyQualifiedName~StandDeploymentTests|FullyQualifiedName~StandReturnTests`.

These runs cover one pilot home fixture on the local macOS OpenGL client. Independent usability, other platforms, controller input, away fixtures and larger campaigns remain outside this check.
