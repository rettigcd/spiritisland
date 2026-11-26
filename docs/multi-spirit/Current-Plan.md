# Plan: powers where a second spirit decides

## How to use this plan and its log

Two files in this folder: `Current-Plan.md` (this file) and `log.md`.

- **The plan is the present and the future.** It never lists finished work.
- **The log is the past.** Append-only; each entry is a `## YYYY-MM-DD HH:MM` heading and a short description.

## Goal

Some powers and cards make a decision for a spirit other than the one playing them. In multiplayer each spirit answers only for
itself and nobody holds the game locked while another player thinks. `SecondarySpirits.md` lists the powers involved and
`SpaceModDecisions.md` lists the space mods that ask a spirit a question.

## Direction (author's decision)

Do not split a multi-spirit power into one action per spirit. Leave it as one action. The first spirit starts it; when a decision
comes up for a different spirit, the action so far is saved and presented to that spirit; this passes on until the action is
complete, then it is committed or rejected. Optimistic: nothing is locked while it waits; the pieces the action needs are assumed to
stay. Replay re-applies the recorded picks to the live game; if replay ever fails, the action starts over.

A power, a mod or a fear/blight card that needs another spirit's answer just asks that spirit. This replaces the earlier plan (queued
single-spirit actions, `IActOnBehalfOf`, `ActionScope.Actor`), which stays on the `split-spirits` branch for reference.

## Next steps

1. **Design the replay for an action that spans spirits.** Questions to settle:
   - Does each recorded pick say which spirit made it, and can the next spirit's options be built by running the picks so far on a
     copy of the game (or live, then rolled back)?
   - Is everything in an action deterministic from the game state and the picks? Drawing from a deck is the likely exception.
   - What does a failed replay keep? The valid picks up to the first bad one, or nothing?
   - How is a waiting action shown to the spirit it waits for, and what happens when that spirit is away?
2. **Space mods and fear/blight cards that ask a spirit** (`SpaceModDecisions.md`): check that each can be reached by the replay;
   groups A and C ask a fixed seat or the mod's owner.
3. **Known bug, not fixed:** accepting Intensify's Fire boost on the damage of a power throws "somehow we did more damage than we
   have available" (seen with Exaltation of the Incandescent Sky; it also happens when the owner plays it).

## Open questions

None at the moment.
