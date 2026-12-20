## What changed and why

<!-- One or two sentences. Link the issue if there is one: Fixes #123 -->

## How you checked it

<!-- tools\Check.ps1 passes. What you tried by hand, on the real knob box if it touches hardware. -->

## Before merging

- [ ] `tools\Check.ps1` passes
- [ ] UI changes follow `docs/patterns.md` (and the house style), with a screenshot below
- [ ] Old `config.json` files still load; new settings have a default
- [ ] Protocol or firmware changes: `docs/protocol.md` updated, protocol version raised, firmware image rebuilt (`tools\Build-Firmware.ps1`)
