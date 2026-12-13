import type { ComponentChildren } from 'preact';
import { useEffect, useRef, useState } from 'preact/hooks';
import type { CardView, InnateStatic, OptionView, SlotView, SpiritStatic, SpiritView } from './api/model';
import { destinationsOf, destroyedSource, slotSource, sourceOf } from './moves';
import { badgeUrl, PRESENCE_IMAGE, presenceHue, presenceImageUrl, resourceName, trackImageUrl } from './images';
import type { OptionTarget } from './api/model';
import type { SourceKey } from './moves';
import { rangeText } from './text';
import { CardRange, CardTarget, CardText } from './cardFace';
import { Coin, Elements, Speed } from './icons';
import { spiritImageUrl } from './spiritImage';
import { hintDone } from './hints';

interface Props {
  spirit: SpiritView;
  /** The spirit's tracks, growth, innate powers and rules. Undefined until the static view has loaded. */
  info: SpiritStatic | undefined;
  /** The game's phase: the growth part is open for Growth and folds away when the game moves on. */
  phase?: string;
  isViewer: boolean;
  options: readonly OptionView[];
  /** The decision's moves by where they start, and the start the player has picked: a track slot or the destroyed pile can be one. */
  moves: ReadonlyMap<SourceKey, readonly OptionView[]>;
  selected: SourceKey | null;
  onSelect(source: SourceKey | null): void;
  /** Picks an action (a card, an innate power, a growth action) to use on a target; with one target it is simply chosen. */
  onPickSource(source: SourceKey): void;
  /** Pointing at an action shows what it could target. */
  onHoverSource(source: SourceKey | null): void;
  /** The chosen action targets spirits, and this one is among them: shown highlighted. */
  reached: boolean;
  /** The picked action's option for this spirit as its target: choosing it uses the action on this spirit. */
  targetOption?: OptionView;
  busy: boolean;
  onChoose(optionId: string): void;
  /**
   * At a table, where a player sees only their own spirit's panel: the other spirits the current choice can target, drawn as badges to the right of this
   * spirit's badge so a power can be dropped on them. `option` is the picked power's option for that spirit (clicking "Use here" chooses it).
   */
  otherSpirits?: readonly { id: string; name: string; reached: boolean; option?: OptionView }[];
}

/** How far apart the badges are, from the panel's right edge (this spirit's badge moves left to make room for the others). */
const BADGE_RIGHT = 10;
const OTHER_BADGE_STEP = 62;

type TrackName = 'energy' | 'cardPlays';

/**
 * Everything about one spirit: its presence tracks, growth, innate powers, special rules and cards. Whatever the current
 * decision is asking about (a track slot, a card, an innate power) is highlighted and can be clicked here as well as in the
 * decision panel.
 */
export function SpiritPanel({ spirit, info, isViewer, options, moves, selected, onSelect, onPickSource, onHoverSource, reached, targetOption, busy, onChoose, otherSpirits = [], phase = 'Growth' }: Props) {
  // The growth part (the growth actions and the two presence tracks) is open for the Growth phase and folds away when the game leaves it (at a table, when
  // every spirit has); the player can open or fold it at any time (until the phase changes). It is open whenever the decision is about something in it, so nothing to choose is hidden.
  const needsGrowthArea = options.some(o => o.target.spirit === spirit.id && (o.target.group != null || o.target.track != null || ['growth', 'track', 'trackPresence', 'destroyedPresence'].includes(o.target.kind)));
  const [userOpen, setUserOpen] = useState<boolean | null>(null);
  useEffect(() => setUserOpen(null), [phase]);
  const growthOpen = needsGrowthArea || (userOpen ?? (phase === 'Growth' || phase === 'Init'));
  const optionWhere = (kinds: readonly string[], match: (o: OptionView) => boolean) =>
    options.find(o => kinds.includes(o.target.kind) && o.target.spirit === spirit.id && match(o));

  const slotOption = (track: TrackName, slot: number) => optionWhere(['track', 'trackPresence'], o => o.target.track === track && o.target.slot === slot);
  const cardOption = (card: string) => optionWhere(['card'], o => o.target.card === card);
  const innateOption = (name: string) => optionWhere(['innate'], o => o.target.card === name);
  // A growth action is picked by which action of which group it is (several can read the same, like two "Place Presence (1)").
  const growthOption = (group: number, action: number) => optionWhere(['growth'], o => o.target.group === group && o.target.action === action);

  // An action offered with its targets is picked (then its target) and pointing at it shows what it could target.
  const actionStart = (match: (t: OptionTarget) => boolean): SourceKey | undefined => {
    const o = options.find(o => o.target.kind === 'act' && o.target.spirit === spirit.id && match(o.target));
    return o ? sourceOf(o.target) ?? undefined : undefined;
  };
  const cardStart = (card: string) => actionStart(t => t.card === card && t.group == null);
  const growthStart = (group: number, action: number) => actionStart(t => t.group === group && t.action === action);
  const useStart = (source: SourceKey) => () => { if (!busy && !justDragged.current) onPickSource(source); };
  // Pointing at an action shows what it could target; pressing and moving drags it onto one of them (a land, or a spirit's badge).
  const pointing = (source: SourceKey, areas?: readonly string[]) => ({
    onMouseEnter: () => onHoverSource(source), onMouseLeave: () => onHoverSource(null),
    onFocus: () => onHoverSource(source), onBlur: () => onHoverSource(null),
    onPointerDown: drag(source, true, undefined, areas),
  });

  const choose = (o: OptionView | undefined) => () => { if (o && !busy && !justDragged.current) onChoose(o.id); };
  // A card that is simply chosen is dragged onto the area its use puts it in: played onto In play, drawn or reclaimed onto the Hand, discarded
  // onto the Discard. What choosing it does comes from the engine (the option's `use`); a use with no area (forget, repeat...) is click only.
  const dragCard = (o: OptionView | undefined) => {
    const to = o ? (AREA_OF_USE[o.target.use ?? ''] ?? []) : [];
    return o && to.length > 0 ? drag(null, true, { option: o, to }) : undefined;
  };
  const rulesDialog = useRef<HTMLDialogElement | null>(null);
  // Choosing a spirit as the target by clicking: the badge is behind the panel's content, so whether the pointer is on it is judged by where it is drawn.
  const badge = useRef<HTMLImageElement | null>(null);
  const onBadge = (x: number, y: number) => {
    const r = badge.current?.getBoundingClientRect();
    return !!r && r.left <= x && x <= r.right && r.top <= y && y <= r.bottom;
  };

  // ---- Details of a card or an innate power: a popover. Hold a finger (or pen) still on it for a moment, or rest the mouse on it, or
  // ---- right-click it. A touch screen has no hover, so this is how it reads a card; it never clashes with a drag, which moves.
  const [peeking, setPeeking] = useState<{ x: number; y: number; content: ComponentChildren } | null>(null);
  const peekTimer = useRef<number | undefined>(undefined);
  const peek = (content: ComponentChildren): PeekHandlers => {
    const show = (x: number, y: number) => { setPeeking({ x, y, content }); hintDone(PEEK_HINT); };
    const hide = () => { window.clearTimeout(peekTimer.current); setPeeking(null); };
    return {
      onPointerDown: (e: PointerEvent) => {
        if (e.pointerType === 'mouse') { hide(); return; } // pressing with a mouse is for clicking or dragging
        const x0 = e.clientX, y0 = e.clientY;
        window.clearTimeout(peekTimer.current);
        peekTimer.current = window.setTimeout(() => show(x0, y0), PEEK_HOLD_MS);
        const stop = () => {
          hide();
          window.removeEventListener('pointermove', onMove);
          window.removeEventListener('pointerup', stop);
          window.removeEventListener('pointercancel', stop);
        };
        const onMove = (ev: PointerEvent) => { if (Math.hypot(ev.clientX - x0, ev.clientY - y0) > 5) stop(); };
        window.addEventListener('pointermove', onMove);
        window.addEventListener('pointerup', stop); // lifting the finger closes it: a peek
        window.addEventListener('pointercancel', stop);
      },
      onPointerEnter: (e: PointerEvent) => {
        if (e.pointerType !== 'mouse') return; // a finger has no hover
        const x = e.clientX, y = e.clientY;
        window.clearTimeout(peekTimer.current);
        peekTimer.current = window.setTimeout(() => show(x, y), PEEK_HOVER_MS);
      },
      onPointerLeave: hide,
      onContextMenu: (e: MouseEvent) => { e.preventDefault(); show(e.clientX, e.clientY); },
    };
  };
  useEffect(() => () => window.clearTimeout(peekTimer.current), []);
  // The Forget area is there only while the decision is to forget one of this spirit's cards.
  const forgetting = options.some(o => o.target.kind === 'card' && o.target.spirit === spirit.id && o.target.use === 'Forget');
  // Cards this spirit is offered that it does not have yet: drawn, so they appear only in the draw area.
  const owned = new Set([...spirit.hand, ...spirit.inPlay, ...spirit.discard].map(c => c.id));
  const drawn: CardView[] = [];
  for (const o of options)
    if (o.target.kind === 'card' && o.target.spirit === spirit.id && o.card && !owned.has(o.card.id) && !drawn.some(c => c.id === o.card!.id)) drawn.push(o.card);
  const ignoreClick = () => justDragged.current;
  const pick = (source: SourceKey) => () => { if (!busy && !justDragged.current) onSelect(selected === source ? null : source); };

  // ---- Presence picked up from a track (or the destroyed pile) can be dragged onto a land it can go to. Press, move, release on a land:
  // ---- it is placed there; released anywhere else, it is put down. A press and release without moving is a click (pick, then click a land).
  const [carrying, setCarrying] = useState(false);
  const carriedPicture = useRef<HTMLImageElement | null>(null);
  const pointer = useRef({ x: 0, y: 0 });
  // The picture under the pointer is moved directly, on every pointer move, rather than by re-drawing the panel.
  const placeCarried = () => {
    const el = carriedPicture.current;
    if (!el) return;
    el.style.left = `${pointer.current.x}px`;
    el.style.top = `${pointer.current.y}px`;
    if (el.dataset.hue) el.style.filter = `hue-rotate(${el.dataset.hue}deg) drop-shadow(0 3px 4px rgba(0, 0, 0, .5))`; // the red picture, turned to the spirit's colour
  };
  const justDragged = useRef(false); // the click that can follow the end of a drag is not a pick
  const stopCarrying = useRef<(() => void) | null>(null);
  useEffect(() => () => stopCarrying.current?.(), []);
  /** The spirit badge (anywhere on the page) under the pointer, if any: judged by where it is drawn, because it sits behind the panel's other things. */
  const badgeUnder = (x: number, y: number) =>
    [...document.querySelectorAll<HTMLElement>('[data-drop-spirit]')].find(b => {
      const r = b.getBoundingClientRect();
      return r.left <= x && x <= r.right && r.top <= y && y <= r.bottom;
    });
  /** The area of this spirit's panel (In play, Discard, the presence tracks...) under the pointer that is one of `allowed`, if any (areas can be inside one another). */
  const zoneUnder = (from: HTMLElement, x: number, y: number, allowed: readonly string[]) =>
    [...(from.closest('.spirit')?.querySelectorAll<HTMLElement>('[data-drop-zone]') ?? [])].find(z => {
      if (!allowed.includes(z.dataset.dropZone!)) return false;
      const r = z.getBoundingClientRect();
      return r.left <= x && x <= r.right && r.top <= y && y <= r.bottom;
    });
  /**
   * @param copyOfButton what is carried: a copy of the button pressed (an action), or, if false, the spirit's presence.
   * @param choice for a card that is chosen rather than aimed: the option, and the areas it can be dropped on to choose it.
   * @param areas for an action aimed at this spirit (a growth action): the areas of the panel it can be dropped on, as well as the badge.
   */
  const drag = (source: SourceKey | null, copyOfButton = false, choice?: { option: OptionView; to: readonly string[] }, areas?: readonly string[]) => (e: PointerEvent) => {
    if (busy || e.button !== 0) return;
    e.preventDefault(); // no text selection while dragging
    const startX = e.clientX, startY = e.clientY;
    let moved = false;
    let copy: HTMLElement | null = null;
    const button = e.currentTarget as HTMLElement;
    const ready = choice?.to ?? areas; // the areas of the panel this can be dropped on
    const onMove = (ev: PointerEvent) => {
      if (!moved && Math.hypot(ev.clientX - startX, ev.clientY - startY) > 5) {
        moved = true;
        if (source) onSelect(source); // picked, so the lands (and spirits) it can reach show
        if (ready) button.closest('.spirit')?.querySelectorAll<HTMLElement>('[data-drop-zone]').forEach(z => z.classList.toggle('drop-ready', ready.includes(z.dataset.dropZone!)));
        if (copyOfButton) {
          copy = button.cloneNode(true) as HTMLElement;
          copy.classList.add('carried');
          button.closest('.spirit')?.appendChild(copy);
        }
      }
      pointer.current = { x: ev.clientX, y: ev.clientY };
      if (copy) { copy.style.left = `${ev.clientX}px`; copy.style.top = `${ev.clientY}px`; }
      if (moved && !copyOfButton) { setCarrying(true); placeCarried(); }
      if (moved) {
        if (!choice) window.dispatchEvent(new CustomEvent('island-over', { detail: document.elementFromPoint(ev.clientX, ev.clientY)?.closest('[data-space]')?.getAttribute('data-space') ?? null })); // the island marks the land under the pointer
        const over = badgeUnder(ev.clientX, ev.clientY);
        // only a badge this drag can be dropped on (a power that targets that spirit) shows the red ring: presence and tokens cannot go on a badge
        const aimed = (source && moves.get(source)) || [];
        document.querySelectorAll('[data-drop-spirit]').forEach(b => b.classList.toggle('drop-over', b === over && aimed.some(o => o.target.toSpirit === b.getAttribute('data-drop-spirit'))));
        const zone = ready ? zoneUnder(button, ev.clientX, ev.clientY, ready) : undefined;
        button.closest('.spirit')?.querySelectorAll('[data-drop-zone]').forEach(z => z.classList.toggle('drop-over', z === zone && !!ready!.includes(z.getAttribute('data-drop-zone')!)));
      }
    };
    const finish = () => {
      window.removeEventListener('pointermove', onMove);
      window.removeEventListener('pointerup', onUp);
      window.removeEventListener('pointercancel', onCancel);
      stopCarrying.current = null;
      copy?.remove();
      window.dispatchEvent(new CustomEvent('island-over', { detail: null }));
      document.querySelectorAll('.drop-over, .drop-ready').forEach(b => b.classList.remove('drop-over', 'drop-ready'));
      setCarrying(false);
    };
    const onUp = (ev: PointerEvent) => {
      finish();
      if (!moved) return;
      justDragged.current = true;
      setTimeout(() => { justDragged.current = false; }, 0);
      if (choice) {
        const target = zoneUnder(button, ev.clientX, ev.clientY, choice.to);
        const zone = target?.getAttribute('data-drop-zone');
        if (target && zone && choice.to.includes(zone)) {
          target.dispatchEvent(new Event('zone-open')); // the card dropped there is shown, so a folded area opens
          onChoose(choice.option.id);
        }
        return;
      }
      const ways = (source && moves.get(source)) || [];
      const land = document.elementFromPoint(ev.clientX, ev.clientY)?.closest('[data-space]')?.getAttribute('data-space');
      const spiritId = badgeUnder(ev.clientX, ev.clientY)?.getAttribute('data-drop-spirit');
      const area = areas ? zoneUnder(button, ev.clientX, ev.clientY, areas)?.getAttribute('data-drop-zone') : undefined; // a growth action dropped on the area that shows what it does
      const move = land ? destinationsOf(ways).get(land) : spiritId ? ways.find(o => o.target.toSpirit === spiritId)
        : area && areas!.includes(area) ? ways.find(o => o.target.toSpirit === spirit.id) : undefined;
      if (move) onChoose(move.id); else onSelect(null);
    };
    const onCancel = () => { finish(); if (moved) onSelect(null); };
    window.addEventListener('pointermove', onMove);
    window.addEventListener('pointerup', onUp);
    window.addEventListener('pointercancel', onCancel);
    stopCarrying.current = finish;
  };
  const presenceTokenImage = `Presence:${spirit.id}`;
  const ownPresencePicture = presenceImageUrl(presenceTokenImage);
  const pile = destroyedSource(spirit.id);

  return (
    <section
      class={`panel spirit ${reached ? 'reached' : ''}`} style={{ '--spirit-image': `url("${spiritImageUrl(spirit.name)}")` }}
      onPointerMove={targetOption ? e => badge.current?.classList.toggle('drop-over', onBadge(e.clientX, e.clientY)) : undefined}
      onPointerLeave={targetOption ? () => badge.current?.classList.remove('drop-over') : undefined}
      onClick={targetOption ? e => { if (!busy && !(e.target as HTMLElement).closest('button') && onBadge(e.clientX, e.clientY)) onChoose(targetOption.id); } : undefined}
    >
      {/* The spirit's badge, behind everything else: where a power that targets this spirit is dropped. */}
      <img ref={badge} class={`spirit-badge ${reached ? 'ready' : ''}`} src={badgeUrl(spirit.name)} alt="" title={spirit.name} width={72} height={72} draggable={false} data-drop-spirit={spirit.id}
        style={otherSpirits.length > 0 ? { right: `${BADGE_RIGHT + OTHER_BADGE_STEP * otherSpirits.length}px` } : undefined} />
      {/* The other spirits the current choice can target, to the right of this badge: a power is dropped on them (or "Use here" is clicked). */}
      {otherSpirits.map((other, k) => (
        <span key={other.id}>
          <img class={`spirit-badge other ${other.reached ? 'ready' : ''}`} src={badgeUrl(other.name)} alt="" title={other.name} width={56} height={56} draggable={false}
            data-drop-spirit={other.id} style={{ right: `${BADGE_RIGHT + OTHER_BADGE_STEP * (otherSpirits.length - 1 - k)}px` }} />
          {other.option && <button type="button" class="choosable target-spirit other" disabled={busy} onClick={choose(other.option)} title={`Use the picked power on ${other.name}`}
            style={{ right: `${BADGE_RIGHT + OTHER_BADGE_STEP * (otherSpirits.length - 1 - k) + 4}px` }}>Use here</button>}
        </span>
      ))}
      <h2>
        {spirit.name}{isViewer ? '' : ' (other player)'}
        {info && info.specialRules.length > 0 && <button type="button" class="rules-button" onClick={() => rulesDialog.current?.showModal()} title="This spirit's special rules">✦ Special rules</button>}
      </h2>
      {/* Out of the flow, below the badge, so showing it moves nothing: the click alternative to dropping the power on the badge. */}
      {targetOption && <button type="button" class="choosable target-spirit" disabled={busy} onClick={choose(targetOption)} title="Use the picked power on this spirit"
        style={otherSpirits.length > 0 ? { right: `${BADGE_RIGHT + OTHER_BADGE_STEP * otherSpirits.length + 7}px` } : undefined}>Use here</button>}
      {info && (
        <>
          <h3 class="fold" title={info.growthPicksNote ? `Pick: ${info.growthPicksNote}` : undefined}>
            <button type="button" class="fold-button" aria-expanded={growthOpen} disabled={needsGrowthArea} onClick={() => setUserOpen(!growthOpen)}>
              Growth{growthOpen ? ` (pick ${info.growthPicks})` : ''}<span class={`chevron ${growthOpen ? 'open' : ''}`} aria-hidden="true">›</span>
            </button>
          </h3>
          {growthOpen && <ul class="growth">
            {info.growthGroups.map((g, gi) => (
              <li key={g.id} class={spirit.growthGroupsUsed.includes(g.id) ? 'used' : ''}>
                <span class="growth-label" title={`Growth ${gi + 1}`}>G{gi + 1}</span>
                {g.actions.map((action, ai) => {
                  const option = growthOption(gi, ai);
                  const start = growthStart(gi, ai);
                  const picture = <GrowthPicture action={action} />;
                  return (
                    <span key={ai}>
                      {start
                        ? <button type="button" class={`choosable growth-action ${selected === start ? 'selected' : ''}`} title={action} disabled={busy} onClick={useStart(start)} {...pointing(start, areaOfGrowth(action))}>{picture}</button>
                        : option
                          ? <button type="button" class="choosable growth-action" title={action} disabled={busy} onClick={choose(option)}>{picture}</button>
                          : <span class="growth-action plain" title={action}>{picture}</span>}
                    </span>
                  );
                })}
                {g.energyChange !== 0 ? <span class="muted"> ({g.energyChange > 0 ? '+' : ''}{g.energyChange} energy)</span> : null}
              </li>
            ))}
          </ul>}
        </>
      )}
      {/* Always there, even with no elements, so what is below it does not move as elements come and go. */}
      <p class="elements-row">{spirit.elements && <Elements text={spirit.elements} />}</p>

      {info && (
        <>
          {/* Beside the tracks: the energy there is now, and the presence that has been destroyed (click it to place it). */}
          {growthOpen && <>
          <div class="presence-tracks track-zone" data-drop-zone="presence">
          {/* around both tracks: where a "place presence" growth is dropped */}
          <div class="track-row track-zone" data-drop-zone="energy">
            <Track title="Energy" track="energy" slots={info.energyTrack} revealed={spirit.presence.energy.revealed} optionFor={slotOption} spirit={spirit.id} moves={moves} selected={selected} pick={pick} drag={drag} busy={busy} choose={choose} />
            <div class="track-side big-coin"><Coin value={spirit.energy} /></div>
          </div>
          <div class="track-row track-zone" data-drop-zone="cardPlays">
            <Track title={`Card plays: ${spirit.presence.cardPlaysPerTurn}`} track="cardPlays" slots={info.cardPlayTrack} revealed={spirit.presence.cardPlays.revealed} optionFor={slotOption} spirit={spirit.id} moves={moves} selected={selected} pick={pick} drag={drag} busy={busy} choose={choose} />
            <div class="track-side">
              {0 < spirit.presence.destroyed && (() => {
                const picture = <><img src="/img/icons/icon_destroyed_presence.png" alt="" width={54} height={54} /><span class="destroyed-count">{spirit.presence.destroyed}</span></>;
                return moves.has(pile)
                  ? <button type="button" class={`destroyed-pile pickable ${selected === pile ? 'selected' : ''}`} disabled={busy} onClick={pick(pile)} onPointerDown={drag(pile)} title={`Place destroyed presence (${spirit.presence.destroyed} in the pile), then choose a land`}>{picture}</button>
                  : <span class="destroyed-pile" title={`${spirit.presence.destroyed} presence destroyed`}>{picture}</span>;
              })()}
            </div>
          </div>
          </div>
          </>}

          <h3>Innate powers</h3>
          {info.innates.map(innate => (
            <Innate key={innate.name} innate={innate} status={spirit.innates.find(i => i.name === innate.name)?.tierStatus ?? []}
              option={innateOption(innate.name)} start={actionStart(t => t.card === innate.name && t.group == null)} selected={selected}
              useStart={useStart} pointing={pointing} busy={busy} choose={choose} peek={peek} />
          ))}
        </>
      )}

      {/* The card areas are always on screen, full width, with their name in the background and their cards to the right. Click the empty part
          of an area to fold or open it (an empty area stays folded; a folded one shows how many cards it holds). One opens by itself when the
          decision is about one of its cards. A card from the hand is dragged onto In play to play it; a card offered from the draw area onto the Hand. */}
      <Zone zone="inPlay" count={spirit.inPlay.length} wanted={spirit.inPlay.some(c => cardOption(c.id) || cardStart(c.id))} ignoreClick={ignoreClick}>
        <CardList cards={spirit.inPlay} optionFor={cardOption} startFor={cardStart} selected={selected} useStart={useStart} pointing={pointing} busy={busy} choose={choose} peek={peek} dragCard={dragCard} />
      </Zone>
      <Zone zone="hand" count={spirit.hand.length} wanted={spirit.hand.some(c => cardOption(c.id) || cardStart(c.id))} startOpen ignoreClick={ignoreClick}>
        <CardList cards={spirit.hand} optionFor={cardOption} startFor={cardStart} selected={selected} useStart={useStart} pointing={pointing} busy={busy} choose={choose} peek={peek} dragCard={dragCard} />
      </Zone>
      {/* Cards newly brought into the game (drawn from the major or minor deck) and offered to this spirit: not in any other area. */}
      {drawn.length > 0 && (
        <Zone zone="draw" count={drawn.length} wanted startOpen ignoreClick={ignoreClick}>
          <CardList cards={drawn} optionFor={cardOption} startFor={cardStart} selected={selected} useStart={useStart} pointing={pointing} busy={busy} choose={choose} peek={peek} detailed dragCard={dragCard} />
        </Zone>
      )}
      <Zone zone="discard" count={spirit.discard.length} wanted={spirit.discard.some(c => cardOption(c.id) || cardStart(c.id))} ignoreClick={ignoreClick}>
        <CardList cards={spirit.discard} optionFor={cardOption} startFor={cardStart} selected={selected} useStart={useStart} pointing={pointing} busy={busy} choose={choose} peek={peek} dragCard={dragCard} />
      </Zone>
      {forgetting && <Zone zone="forget" count={0} wanted={false} ignoreClick={ignoreClick}>{null}</Zone>}
      {info && info.specialRules.length > 0 && (
        <dialog class="rules-dialog" ref={rulesDialog} onClick={e => { if (e.target === rulesDialog.current) rulesDialog.current?.close(); }}>
          <form method="dialog" class="log-head">
            <h2>{spirit.name}: special rules</h2>
            <button type="submit" class="dialog-close" aria-label="Close" title="Close">
              <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round"><path d="M5 5l14 14M19 5L5 19" /></svg>
            </button>
          </form>
          {info.specialRules.map(r => <p key={r.title}><strong>{r.title}.</strong> {r.description}</p>)}
        </dialog>
      )}
      {peeking && <PeekPopover at={peeking}>{peeking.content}</PeekPopover>}
      {carrying && (
        <img class="presence-carried" src={ownPresencePicture ?? PRESENCE_IMAGE} alt="" width={45} height={45} draggable={false}
          ref={el => { carriedPicture.current = el; placeCarried(); }}
          data-hue={ownPresencePicture ? undefined : presenceHue(presenceTokenImage)} />
      )}
    </section>
  );
}

interface TrackProps {
  title: ComponentChildren;
  track: TrackName;
  slots: readonly SlotView[];
  /** Indexes of the slots whose presence has been taken: those are the ones whose benefit you now have. */
  revealed: readonly number[];
  optionFor(track: TrackName, slot: number): OptionView | undefined;
  spirit: string;
  moves: ReadonlyMap<SourceKey, readonly OptionView[]>;
  selected: SourceKey | null;
  pick(source: SourceKey): () => void;
  /** Starts dragging the presence on this start (a press on it). */
  drag(source: SourceKey): (e: PointerEvent) => void;
  busy: boolean;
  choose(o: OptionView | undefined): () => void;
}

function Track({ title, track, slots, revealed, optionFor, spirit, moves, selected, pick, drag, busy, choose }: TrackProps) {
  return (
    <div class="track">
      <span class="track-label">{title}</span>
      <ol class="slots">
        {slots.map((slot, i) => {
          const open = revealed.includes(i);
          const option = optionFor(track, i);
          const source = slotSource(spirit, track, i);
          const movable = !option && moves.has(source); // presence that can be moved from this slot to a land
          // The presence sits on its slot's picture, a little above it; once taken, the slot is bare. A slot that presence can be put
          // back on shows a faint presence to click. Clicking the presence (not the slot) is how a slot is chosen.
          const classes = `slot-token ${open ? 'gone' : ''} ${option ? 'choosable' : ''} ${movable ? 'pickable' : ''} ${selected === source ? 'selected' : ''}`;
          const clickable = option ? choose(option) : movable ? pick(source) : null;
          const tokenImage = `Presence:${spirit}`;
          const own = presenceImageUrl(tokenImage);
          const picture = (
            <img src={own ?? PRESENCE_IMAGE} alt="presence" width={40} height={40} draggable={false}
              style={own ? undefined : { filter: `hue-rotate(${presenceHue(tokenImage)}deg)` }} />
          );
          return (
            <li key={i} class={`slot ${open ? 'revealed' : 'covered'}`}>
              <img class="slot-icon" src={trackImageUrl(slot.id)} alt={slot.label} title={slot.label} width={40} height={53} loading="lazy" decoding="async" />
              {clickable
                ? <button type="button" class={classes} disabled={busy} onClick={clickable} onPointerDown={!option && movable ? drag(source) : undefined} title={option ? slot.label : 'Pick up this presence, then choose a land'}>{picture}</button>
                : !open && <span class={classes}>{picture}</span>}
            </li>
          );
        })}
      </ol>
    </div>
  );
}

interface ZoneProps {
  zone: string;
  count: number;
  /** The decision is about one of its cards: it opens (the player can still close it, and open it again). */
  wanted: boolean;
  startOpen?: boolean;
  /** True for the click that ends a drag, which is not a request to fold or open. */
  ignoreClick(): boolean;
  children: ComponentChildren;
}

/**
 * A card area, always shown at full width with its name behind it, so a card can be dropped on it. Clicking its empty part (not a card)
 * folds or opens it; an area with no cards stays folded and does nothing. Folded, it shows only how many cards it holds.
 */
function Zone({ zone, count, wanted, startOpen = false, ignoreClick, children }: ZoneProps) {
  const [opened, setOpened] = useState(startOpen);
  const element = useRef<HTMLDivElement | null>(null);
  useEffect(() => { if (wanted) setOpened(true); }, [wanted]);
  useEffect(() => { // a card dropped on the area opens it
    const el = element.current;
    const open = () => setOpened(true);
    el?.addEventListener('zone-open', open);
    return () => el?.removeEventListener('zone-open', open);
  }, []);
  const open = 0 < count && opened;
  const toggle = (e: MouseEvent) => {
    if (0 < count && !ignoreClick() && !(e.target as HTMLElement).closest('button')) setOpened(!opened);
  };
  return (
    <div class={`zone zone-${zone} ${open ? 'open' : 'folded'} ${0 < count ? 'has-cards' : ''}`} data-drop-zone={zone} onClick={toggle} ref={element}>
      {!open && 0 < count && <span class="zone-count" title={`${count} card${count === 1 ? '' : 's'}; click to open`}>{count}</span>}
      {open && children}
    </div>
  );
}

/**
 * Where a growth action that targets the spirit can be dropped, besides the spirit's badge, by what it does (its text): what it gains goes where it
 * shows up. Placing presence goes to the area around both presence tracks (the presence to place is then picked from one, and dragged to a land), energy to the energy track,
 * extra card plays to the card play track, power cards and reclaimed cards to the Hand, discarding to the Discard.
 * (The names are those of the growth pictures, so they are the same words the engine uses.)
 */
function areaOfGrowth(action: string): readonly string[] | undefined {
  const a = action.toLowerCase();
  if (/place presence/.test(a)) return ['presence']; // choosing it asks which presence to place (from either track): that is dragged to a land next
  if (/reclaim/.test(a)) return ['hand'];
  if (/discard/.test(a)) return ['discard'];
  if (/gain.*power card|draw power card/.test(a)) return ['hand'];
  if (/extra card/.test(a)) return ['cardPlays'];
  if (/energy/.test(a) && !/lose/.test(a)) return ['energy'];
  return undefined;
}

/** The card area a card is dropped on, by what choosing it does (the engine's CardUse). */
const AREA_OF_USE: Record<string, readonly string[]> = { Play: ['inPlay'], AddToHand: ['hand'], Reclaim: ['hand'], Discard: ['discard'], Forget: ['forget'] };
const USE_TEXT: Record<string, string> = {
  Play: 'Choose it to play it', AddToHand: 'Choose it to add it to your hand', Reclaim: 'Choose it to reclaim it', Discard: 'Choose it to discard it',
  Forget: 'Choose it to forget it', Repeat: 'Choose it to repeat it', Gift: 'Choose it to give it', Impend: 'Choose it to impend it',
};

/** The first-time hint that teaches this (shown in GameScreen until a card's details have been opened once). */
export const PEEK_HINT = 'peek-card';

/** How long a finger rests on a card before its details open, and how long the mouse rests on one. */
const PEEK_HOLD_MS = 450;
const PEEK_HOVER_MS = 500;

/** The handlers that open a card's details (see peek in SpiritPanel). */
interface PeekHandlers {
  onPointerDown(e: PointerEvent): void;
  onPointerEnter(e: PointerEvent): void;
  onPointerLeave(): void;
  onContextMenu(e: MouseEvent): void;
}

/** Floats above the pointer (below it when too near the top), kept on screen. It takes no clicks. */
function PeekPopover({ at, children }: { at: { x: number; y: number }; children: ComponentChildren }) {
  const place = (el: HTMLElement | null) => {
    if (!el) return;
    const width = Math.min(el.querySelector('.power-card') ? 280 : 320, window.innerWidth - 16);
    el.style.width = `${width}px`;
    el.querySelectorAll<HTMLElement>('.power-card-text').forEach(fitCardText); // now that the card has its width
    el.style.left = `${Math.max(8, Math.min(at.x - width / 2, window.innerWidth - width - 8))}px`;
    const height = el.offsetHeight;
    const above = at.y - 18 - height; // above the pointer if it fits, else below, and always on the screen
    el.style.top = `${above >= 8 ? above : Math.max(8, Math.min(at.y + 26, window.innerHeight - height - 8))}px`;
  };
  return <div class="peek" role="tooltip" ref={place}>{children}</div>;
}

/** The elements in the order a power card lists them down its side, each in a place of its own (as the desktop apps draw it). */
const CARD_ELEMENTS = ['sun', 'moon', 'fire', 'air', 'water', 'earth', 'plant', 'animal'];
/** "-If you have- 2 air:" in a card's text: what follows only happens with those elements. */
const IF_YOU_HAVE = /-If you have-\s*([^:]+):/;

/**
 * A card's text as lines, the way the printed card sets it: each sentence on its own line, and "-or-" on a line of its own.
 * The space between them (--gap, more around "-or-") is set by fitCardText to what the card has room for.
 */
function CardLines({ text }: { text: string }) {
  const lines = text.replace(/\s*-or-\s*/g, '\n-or-\n').replace(/\.\s+/g, '.\n').trim().split('\n').filter(Boolean);
  return <>{lines.map((line, i) => <span key={i} class={line === '-or-' ? 'card-line card-or-line' : 'card-line'}><CardText text={line} /></span>)}</>;
}

/** The elements a card's threshold needs ("2 sun,1 air"), each as its number and then its token, in one row. A word that isn't an element stays text. */
function Threshold({ text }: { text: string }) {
  const needs = text.split(',').map(s => s.trim()).filter(Boolean);
  return (
    <div class="power-card-needs" aria-label={needs.join(', ')}>
      {needs.map(need => {
        const m = /^(\d+)\s+(\w+)$/.exec(need);
        const el = m?.[2]!.toLowerCase();
        return m && el && CARD_ELEMENTS.includes(el)
          ? <span key={need}><b>{m[1]}</b><img src={`/img/element_tokens/element_token_${el}.png`} alt="" /></span>
          : <span key={need}>{need}</span>;
      })}
    </div>
  );
}

/**
 * Fits a card's text to its box. Where there is room, its sentences are spaced apart (the most space that fits, up to 8 units, and half again
 * around "-or-"); where there isn't, the text is made smaller until it fits, as the desktop apps do (down to 60%).
 * Run once the card has the width it is shown at.
 */
function fitCardText(el: HTMLElement) {
  const overflows = () => el.scrollHeight > el.clientHeight + 1;
  el.style.fontSize = '';
  for (let gap = 8; gap >= 0; gap -= 2) {
    el.style.setProperty('--gap', String(gap));
    if (!overflows()) return;
  }
  for (let scale = 0.95; overflows() && scale >= 0.6; scale -= 0.05)
    el.style.fontSize = `calc(${(13 * scale).toFixed(2)} * var(--u))`;
}

/**
 * A power card drawn like the desktop apps draw it (SpiritIsland.Utilities' PowerCardImageBuilder): the cost on a coin in the corner, the
 * elements down the left side, the name and the card's picture (artwork/powers), the speed, range and target in a band, what it does, and
 * who painted the picture. It is laid out on the same 300x420 grid, scaled to the width it is shown at.
 */
function CardDetails({ card, use }: { card: CardView; use?: string | null }) {
  const speed = card.speed.toLowerCase().includes('fast') ? 'fast' : 'slow';
  const has = new Set(card.elements.toLowerCase().split(/[\s,]+/));
  const split = IF_YOU_HAVE.exec(card.instructions);
  const top = split ? card.instructions.slice(0, split.index) : card.instructions;
  const bottom = split ? card.instructions.slice(split.index + split[0].length) : '';
  return (
    <>
      <div class={`power-card ${speed}`}>
        <div class="power-card-inner" />
        {CARD_ELEMENTS.map((el, i) => has.has(el) &&
          <img key={el} class="power-card-element" style={{ '--row': i }} src={`/img/element_tokens/element_token_${el}.png`} alt={el} title={el} />)}
        <h4 class="power-card-title">{card.name}</h4>
        <img class="power-card-art" src={`/img/powers/${encodeURIComponent(card.name)}.png`} alt=""
          onError={e => { (e.currentTarget as HTMLImageElement).style.visibility = 'hidden'; }} />
        <dl class="power-card-band">
          <div><dt>Speed</dt><dd><Speed speed={card.speed} /></dd></div>
          <div><dt>Range</dt><dd aria-label={rangeText(card.range)}><CardRange range={card.range} /></dd></div>
          <div><dt>Target</dt><dd aria-label={card.target}><CardTarget target={card.target} /></dd></div>
        </dl>
        <div class="power-card-text">
          <p><CardLines text={top} /></p>
          {split && (
            <div class="power-card-threshold">
              <div class="power-card-if">If you have</div>
              <Threshold text={split[1]!} />
              <p><CardLines text={bottom} /></p>
            </div>
          )}
        </div>
        <div class="power-card-artist"><img src="/img/icons/icon_artist_palette.png" alt="" />{card.artist}</div>
        <div class="power-card-cost" aria-label={`${card.cost} energy to play`}>
          <img src={`/img/cards/card_cost_${speed}.png`} alt="" /><span>{card.cost}</span>
        </div>
      </div>
      {use && USE_TEXT[use] && <p class="peek-use">{USE_TEXT[use]}.</p>}
    </>
  );
}

function InnateDetails({ innate }: { innate: InnateStatic }) {
  return (
    <>
      <h4>{innate.name} <Speed speed={innate.speed} /></h4>
      <p class="muted">Range {rangeText(innate.range)} · {innate.target}</p>
      <p>{innate.instructions}</p>
      <ul class="peek-tiers">
        {innate.tiers.map((t, i) => <li key={i}><Elements text={t.threshold} /> {t.effect}</li>)}
      </ul>
    </>
  );
}

interface PickProps {
  /** Set when the power is offered with its targets: the start of its choices. */
  selected: SourceKey | null;
  useStart(source: SourceKey): () => void;
  pointing(source: SourceKey): Pointing;
}

/** The handlers that make pointing at (or focusing) an action show what it could target. */
interface Pointing { onMouseEnter(): void; onMouseLeave(): void; onFocus(): void; onBlur(): void }

interface InnateProps extends PickProps {
  start: SourceKey | undefined;
  innate: InnateStatic;
  /** For each tier: "Yes" if this turn's elements meet it, "AsPrepared" if they could with the elements being prepared, otherwise "No". */
  status: readonly string[];
  option: OptionView | undefined;
  busy: boolean;
  choose(o: OptionView | undefined): () => void;
  peek(content: ComponentChildren): PeekHandlers;
}

function Innate({ innate, status, option, start, selected, useStart, pointing, busy, choose, peek }: InnateProps) {
  const details = peek(<InnateDetails innate={innate} />);
  return (
    <div class="innate">
      <h4 {...details}>
        {innate.name}
        <span class="muted"> <Speed speed={innate.speed} /> · range {rangeText(innate.range)} · {innate.target}</span>
        {start
          ? <button type="button" class={`choosable ${selected === start ? 'selected' : ''}`} disabled={busy} onClick={useStart(start)} {...pointing(start)}>Use</button>
          : option && <button type="button" class="choosable" disabled={busy} onClick={choose(option)}>Use</button>}
      </h4>
      {/* Which tiers are met is what matters while acting, so that stays on screen; what each one does is in the details. */}
      <ul class="tiers" {...details}>
        {innate.tiers.map((t, i) => (
          <li key={i} class={`tier tier-${(status[i] ?? 'No').toLowerCase()}`}>
            <Elements text={t.threshold} />
          </li>
        ))}
      </ul>
    </div>
  );
}

interface CardListProps extends PickProps {
  cards: readonly CardView[];
  optionFor(card: string): OptionView | undefined;
  startFor(card: string): SourceKey | undefined;
  busy: boolean;
  choose(o: OptionView | undefined): () => void;
  /** Starts dragging a card that is chosen by clicking (not aimed): onto the area it goes to. */
  dragCard?(o: OptionView | undefined): ((e: PointerEvent) => void) | undefined;
  peek(content: ComponentChildren): PeekHandlers;
  /** Each card with its full text, one to a row: for cards being drawn, where the text is what the choice is made on. */
  detailed?: boolean;
}

function CardList({ cards, optionFor, startFor, selected, useStart, pointing, busy, choose, dragCard, peek, detailed = false }: CardListProps) {
  return (
    <div>
      <ul class={`cards ${detailed ? 'detailed' : ''}`}>
        {cards.map(c => {
          const option = optionFor(c.id);
          const start = startFor(c.id);
          return (
            <li key={c.id} {...peek(<CardDetails card={c} use={option?.target.use} />)}>
              <button
                type="button" class={`${option || start ? 'choosable' : ''} ${start && selected === start ? 'selected' : ''}`} disabled={busy || !(option || start)}
                onClick={start ? useStart(start) : choose(option)} {...(start ? pointing(start) : { onPointerDown: dragCard?.(option) })}
              >
                <Coin value={c.cost} title="energy to play" speed={c.speed} /> {c.name} <span class="card-elements"><Elements text={c.elements} /></span>
                {detailed && <span class="card-text">Range {rangeText(c.range)} · {c.target}. {c.instructions}</span>}
              </button>
            </li>
          );
        })}
      </ul>
    </div>
  );
}

/** A growth action's picture, as the MAUI app shows it (artwork/growth, named from the action's text); the text itself if there is none. */
function GrowthPicture({ action }: { action: string }) {
  const [missing, setMissing] = useState(false);
  return missing
    ? <>{action}</>
    : <img class="growth-picture" src={`/img/growth/growth_${resourceName(action)}.png`} alt={action} draggable={false} onError={() => setMissing(true)} />;
}
