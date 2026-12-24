# Plan: a self-play runner and an agent that plays solo

**Paused 2026-12-23** by the author. `paused.md` says where it stands and what to do next.

The plan is the present and the future; it never lists finished work. `log.md` is the past (append-only, `## YYYY-MM-DD
HH:MM` entries). Results by spirit: `all-spirits.md`. Engine bugs found: `engine-bugs.md`. Reviews of single games:
`reviews/`.

## Status

- The bot plays solo games well: it wins about 3 games in 4, across all 37 spirits.
- 4-5 spirits still lose most games; 3 of them are support spirits, which solo play under-rates.
- Gains now come from reading single losses, including the author's own games, and turning the missing plan into a rule.
- Playing in volume keeps finding engine bugs, which get fixed on `main` as they turn up.
- Still ahead: adversaries and other boards, the openings table (River only so far), the spirit reviewer, and
  multiplayer.

## Goals

1. **A seat-filler.** Holds one seat in a multiplayer game when a player steps away (deferred to the end).
2. **An opening analyst.** Finds the best opening for each spirit.
3. **A spirit reviewer.** Judges a new spirit: too strong or too weak, by win rate against the known spirits. ("Too simple"
   was dropped by the author, see step 3.)

**Solo first (author's decision).** A strong solo player should be a decent multiplayer one. Solo scope removes
teammates from the rollouts and other spirits' hidden hands. Goals 2 and 3 are judged solo anyway.

## Where it stands

- **Policy:** `look:<n>:rules3:2` (`LookaheadPolicy`).
  - A game-ending rollout scores +-100.
  - `LookaheadPolicy.SpiritRulePrompts` hands some prompts to the rules instead of the search. Examples: Vital
    Strength's growth cycle; Dances' card plays and Impending.
  - Filters remove options that are never right. Examples: placing a presence moved off the board while a track has
    one; a second Behemoth Rises while the innate is unused.
- **All spirits at look:32:**
  - seeds 41-55: 391/555
  - seeds 56-70: 407/555
  - seeds 71-85: 405/555
- **Single-spirit focus (done):** every low-complexity spirit is above 50% held out.
  - River 86%, Lightning 70%, Eyes Watch 92%, Shadows 71%.
  - Devouring Teeth 96%, Fathomless Mud 82%, Rising Heat 69%, Sun Bright 64%.
  - Vital Strength about 50% at look:32 and 64% at look:64.
- **Low at look:32, held out on seeds 101-130:**
  - Fractured Days 0-1 of 30
  - Finder 5-6
  - Shifting Memory 7-12
  - Starlight 13
  - Vital Strength 16 (board A); 4-8 of 15 on seeds 41-85
- **Plans that moved weak spirits** (as rules; details in the log):
  - Ember-Eyed: an engine bug, then no second rise. 0 -> 12 of 15.
  - Dances: keep plays for Impending. 3 -> 21 of 30.
  - Thunderspeaker: `afford`, plus majors only when payable. 6 -> 27 of 30.
  - Vengeance: `afford`.
  - Shifting Memory and Heart: `bank`, saving energy for a card not yet payable.
  - All spirits: the board-placement filter, +30 wins.
- **Tried and not adopted:** the major-card rules from the author's Vital Strength win (taking majors alone doesn't
  help); unlocked-growth rules for Starlight; most profile variants for Finder; `bank` for spirits that already grow
  energy.

## Method

1. **Measure** a spirit on fixed seeds (tune on 101-130; confirm on 131-160 or fresh seeds).
2. **Read a loss** (`--replay`) or an author's game, and name the plan the policy lacks.
3. **Write it as a rule:**
   - an extra in `RulesPolicy`, gated by the spirit's profile;
   - where the search would undo it, also a filter before the search, an entry in `SpiritRulePrompts`, or an override
     in `LookaheadPolicy`.
4. **Keep it only if it wins on both seed sets.** Log every attempt, kept or not.
5. **Re-run all spirits on fresh seeds** now and then, as a regression check and to find engine bugs.

## Open

- **Weak spirits, one at a time:**
  - Starlight and Finder: each loss read once; the plans tried are in the log.
  - Shifting Memory: still ends rounds with $6-10 unspent; plays, not energy, are short.
  - Fractured Days: parked as a support spirit.
- **Vital Strength:** the author's wins show majors used on purpose:
  - Vanish Softly Away on the land that just built a City;
  - Draw of the Fruitful Earth to stack Dahan for Rituals of Destruction.

  Parked: card-by-card targeting rules. The effect and readiness features in `features.md` are meant to cover these
  plays without naming the cards.
- **Expert iteration, without per-spirit rules** (direction set 2026-12-23): describe options by what they do, not by
  card or spirit; `features.md` is the specification and holds the build order. Done: per-land and game features
  (`LandFeatures`, recorded as `lf`) and each option's measured effect (`EffectTally`, recorded as `effects`); River data
  collected (200 games, 20k decisions); a model on the measured effects copies the search's choice 47% of the time
  against 36% for `rules3`, with level regret. Predicting the effects from the option alone fails (damage effects
  R^2 0.1-0.3); a ranker straight from the option's description (rollout-free, no names) reaches 44% / regret 3.9
  against rules3 36% / 4.0 (ceiling with measured effects 48% / 3.3). Card reach (`CardReach`) added nothing (44%). The
  ranker beats rules3 on presence placement (27% against 4%) and Growth, loses on damage assignment (44% against 57%).
  Next: a hybrid (the ranker where it beats rules3), and play it: as the search's rollout policy, compared on win rate;
  agreement with the search is only a proxy. Then the held-out-spirit test. No new per-spirit rules meanwhile.
- **Expert iteration** (agreed 2026-12-11): the search plays; learned parts copy and guide it; repeat.
  1. Evaluation: position-aware inputs (per-land snapshots from `SELFPLAY_FEATURES`); non-linear models tie the linear
     one on whole-board totals.
  2. A learned rollout policy that copies the search's choices, replacing `rules3` inside rollouts; later, a fast player
     with no search.
  3. Cheaper search: shorter rollouts once the evaluation is good; don't search decisions the rules already get right
     (damage assignment).
  4. Expert review: the author annotates losses (`reviews/README.md`); annotated decisions become test positions.
- **Per-spirit weights:** `LookaheadPolicy.SpiritWeights`. Only Wounded Waters uses its own fit
  (`scripts/fit_values.py`).
- **Harder settings, when the author wants them:** adversaries and boards B-F. Untuned, but clean under random play.
- **Stale doc:** `spirits/thunderspeaker.md` predates `afford` and `majorif`; Thunderspeaker now wins 27 of 30.

## Steps (numbers kept: the log refers to them)

1. Runner. Done.
2. Baselines (`random`, `rules`). Done.
3. **Dropped (author, 2026-12-23):** the "too simple" metric. Run over all 37 spirits (10 seeds, `look:16`) it ran 31-54%
   and did not separate simple from fiddly spirits (River 41%). The `searched`/`mattered`/`meanSpread` columns stay in the CSV.
4. **Make the policy play well.** Current focus: see Where it stands and Method.
5. **Openings table** (`--openings`, beam search over round-1 decisions; `openings-river.md`):
   - Wins are too rare to rank lines, so lines are ranked by survival, 32 rollouts per option.
   - Done for all 37 spirits: `openings.md`, checked against `strategies/*.txt` for three spirits. Still to do: decide how
     many seeds make the table stable.
   - The author's strategies are a check and a competitor, never an input to the search.
6. **Spirit evaluation** (goal 3): win rate against known-balanced spirits at matched difficulty, plus engine errors. Reference table: 37 spirits, 10 seeds each (1 run, 16 minutes). Support spirits
   (Fractured Days, Shifting Memory, Finder) read low solo.
7. **Deferred, goal 1:** a multi-spirit `AgentGame`, then a bot in a live seat.
8. **Engine bugs:** fix them as runs hit them. One commit each, with a test, cherry-picked to `main`. Run any new policy
   over the full matrix before trusting it.
9. **Engine study** (`engine-study.md`, `engine-table.md`): the power score (`PowerMeter`) and the `eng:<n>` policy are
   built. Parked: adopting `eng:4` per spirit, and distilling it into cheap track and card rules.

## Design decisions (author's)

- **Policy and runner are separate.** The runner owns seeds and bookkeeping; a policy only answers decisions.
- **One CSV row per game to a file; only totals to the console.** Replay one seed verbosely to diagnose.
- **Determinization.** Each rollout reshuffles what the spirit hasn't seen (invader deck, power decks, face-down fear
  cards). Without it, the search would exploit the deck order.
- **The reported score is the official optional score** (`GameScore`, rulebook p23), shown unaltered. The search's
  payoff is separate (`Payoff.Of`), because the official score rewards losing fast.
- **Strategies from the author** may go into the policy as named per-spirit rules, since playing well is the priority.
  They are never fed into the openings search.

## Tool reference

- **Runner:** `dotnet run --project SpiritIsland.SelfPlay -c Release -- --help`.
  - Selects games with `--spirits`, `--boards`, `--adversaries` and `--seeds`; `--policy` picks the player.
  - `--replay <seed>` prints every decision; `--list` names the spirits, boards and adversaries.
  - Games run in worker processes (`--threads`). A crash or a timeout (`--timeout`, default 300 s) costs one game and is
    recorded as such.
  - The game seed reproduces a game exactly.
- **Policies:**
  - `random`
  - `rules` / `rules2` / `rules3`: rules; `rules3` is per spirit
  - `mc:<n>:<inner>`: flat Monte Carlo
  - `look:<n>:<inner>:<phases>`: the lookahead
  - `eng:<n>`: engine decisions in rounds 1-4, searched for the power score
- **Environment variables:**
  - `SELFPLAY_PROFILES=<json>`: try profiles without a rebuild. The first `+`-word of each value is dropped, so start
    values with `x+`.
  - `SELFPLAY_RULE_PROMPTS`: send prompts to the rules.
  - `SELFPLAY_KEEP_BOARD_PLACE`: turn the board-placement filter off.
  - `SELFPLAY_TRACE_ROLLOUTS`: print what the rollouts do.
  - `SELFPLAY_STACK`: full stack traces.
  - `SELFPLAY_DUMP_AT`: save the checkpoint at a given decision.
  - `SELFPLAY_FEATURES`: write evaluation features per round.
- **Build while something runs:** a running server or runner locks its `bin`, so build with `-o <elsewhere>`.
- **The machine:** 8 physical cores. Two runs with 4 workers each share it well.

## Open questions

- **Solo under-rates support spirits** (Fractured Days, Shifting Memory, Finder): a known false negative for goal 3.
  Flag it in reports rather than solve it.
- **Search under-rates openings that need skilled follow-up**, since rollouts play the rest of the game by rules.
  Check the openings table against the author's strategies.
- **Goal 1's live seat** is a different seam from `AgentGame` (probably `UserGateway`). It needs attaching and detaching
  mid-game, and an answer within the prompt timeout. A search would read other seats' hands, so the bar there is a
  careful rules player that "does not throw the game".
