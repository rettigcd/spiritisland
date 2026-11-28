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

## Design (author's decisions)

- **What is kept while an action waits:** only the pick list, each pick tagged with the spirit that made it. The next spirit's options are found by running the action again from its start with the picks so far, on the game under the lock; when it reaches a decision with no pick the game is loaded back from a save taken just before, so nothing of the unfinished action stays. Nothing stays running while it waits, so it can be saved and loaded.
- **Not deterministic:** a replay that draws different cards is unlikely and rare; when it happens, the action starts over.
- **A failed replay keeps nothing:** the action starts over from its first pick.
- **Telling the spirit it waits for:** the spirit is told at once, on a side channel, that it is part of another spirit's action and that the other spirit is waiting. It does not interrupt: the spirit can finish its own prompt or action on its main channel, or switch to the side channel and answer the other question first. (A suggestion by the author: if it proves too hard, simplify.)
- **Several actions waiting on one spirit:** each lives in its own side channel, and the spirit picks which channel to answer on.
- **A spirit that does not answer:** after 2 minutes the spirit that started the action is asked to pick for it. The starter sees the absent spirit's options.
- **A done spirit:** a spirit that is done with the step is reopened (not done) until it has answered; the step cannot finish while an action waits on it.

- **Questions in the Invader phase (author's decision, 2026-11-28):** the plan is for all boards to run in parallel, each spirit dealing with its own board's questions (its cascading blight, its Ravage) on its front channel. A question that belongs to a spirit other than the one the action belongs to (a skip that another spirit's power left in the land, a mod that asks its owner) goes to that spirit's side channel. Either way the Invader action is blocked until the question is answered.

## Next steps

1. **Space mods, fear cards and blight cards that ask a spirit** (`SpaceModDecisions.md`): groups A and C ask a fixed seat or the mod's owner. Built and tested: in the Invader phase a decision of a spirit other than seat 0 goes to that spirit's side channel, and the action waits. Fourteen mods are played both ways in `InvaderMods_Tests` and end in the same state, and the Venomous Spiders skip is tested separately. Not run, because they do not ask anything in the Invader phase (checked 2026-11-28, see the log): the group B mods, Consider a Harmonious Nature tier 1, Sleep and Never Waken, Cleaning Up Messes Is a Drag, Scotland's blight removal, Habsburg's bonus damage, Fear Pushes Invaders and Keep Watch for New Incursions (a bug). What is left: play each Fear card (30) and each blight card (13) in the Invader phase both ways, as the mods are; the other prompts in `SeriesAndSeatZero.md` (the multi-player plan, step 2); and, later, each spirit's own board in parallel on its front channel.

## Open questions

None at the moment.
