import { useEffect, useLayoutEffect, useRef, useState } from 'preact/hooks';
import type { GameView, LogLineView, OptionView, SpaceGeometry, StaticView, TokenView } from './api/model';
import { isPresence, PRESENCE_IMAGE, presenceHue, presenceImageUrl, STRIFE_IMAGE, tokenImageUrl } from './images';
import { destinationsOf, tokenSource } from './moves';
import type { SourceKey } from './moves';
import { boardOptions, spacesOf, tokenKey } from './options';
import { insetPolygon, turnPoint } from './geometry';
import { usePanZoom } from './usePanZoom';
import { arriving, EffectsLayer, useEffects } from './Effects';
import { Chips } from './Chips';
import type { CountStyle } from './countStyle';

/** How far below a piece's middle the top face of its top chip is, as a share of the piece's size: so the piece looks to stand on it. */
const CHIP_RISE = 0.34;
/** A chip is as wide as its piece's picture, except for pieces whose picture has a base much narrower than itself. */
const CHIP_WIDTH: Record<string, number> = { Explorer: 0.5 };

interface Props {
  staticView: StaticView;
  view: GameView;
  /** The game's log: its new lines say what moved and what the invaders did. */
  log: readonly LogLineView[];
  options: readonly OptionView[];
  /** The option the player is pointing at in the decision panel, so the island can show where it applies. */
  hovered: OptionView | null;
  /** The action the pointer is on (a card, an innate power): the lands it could target are shown. */
  hoveredSource: SourceKey | null;
  /** The decision's moves by where they start, and the start the player has picked (if any). */
  moves: ReadonlyMap<SourceKey, readonly OptionView[]>;
  selected: SourceKey | null;
  onSelect(source: SourceKey | null): void;
  disabled: boolean;
  /** Lands are drawn with their terrain's picture (otherwise a flat colour). */
  pictures: boolean;
  onChoose(optionId: string): void;
  /** With several boards: the board to fill the screen with (null shows the whole island). */
  focusBoard?: string | null;
  /** How stacked pieces are counted: written (x2) or as chips. */
  countStyle?: CountStyle;
  /** How many degrees each rotate button turns the board. */
  rotationStep?: number;
  /** Something is waiting to be read: the island keeps showing the board as it was, and what changed is shown (moving) once it is released. */
  held?: boolean;
}

/** A token being dragged: where it started, whether it has really moved yet (a click is not a drag), and where the pointer is. */
interface Drag {
  source: SourceKey;
  token: TokenView;
  space: SpaceGeometry;
  wasSelected: boolean;
  startX: number;
  startY: number;
  moved: boolean;
  at: { x: number; y: number };
}

/** A stable colour per name: good enough to tell tokens apart until there are pictures. */
function colourOf(name: string, lightness: number): string {
  let h = 0;
  for (const ch of name) h = (h * 31 + ch.charCodeAt(0)) >>> 0;
  return `hsl(${h % 360} 55% ${lightness}%)`;
}

const terrainFill: [RegExp, string][] = [
  [/ocean/i, '#9ec9e8'],
  [/jungle/i, '#9fd39a'],
  [/wetland/i, '#9ad6cf'],
  [/sands/i, '#ecd89a'],
  [/mountain/i, '#c4b7a8'],
];
const fillOf = (terrain: string) => terrainFill.find(([re]) => re.test(terrain))?.[1] ?? '#dddddd';

// EXPERIMENT (easy to roll back): each land is filled with its terrain's picture, repeated, instead of a flat colour.
const terrainPicture: [RegExp, string][] = [
  [/ocean/i, 'ocean'], [/jungle/i, 'jungle'], [/wetland/i, 'wetlands'], [/sands/i, 'sand'], [/mountain/i, 'mountains'],
];
const pictureOf = (terrain: string) => terrainPicture.find(([re]) => re.test(terrain))?.[1];
const TILES_ACROSS = 6; // how many times the picture repeats across the board's width

/**
 * How many of the island's own units one screen pixel is. The island is drawn in the server's units (about 1.5 wide), so an
 * outline that should be a few pixels thick is a few of these. (CSS's `vector-effect: non-scaling-stroke` would do this, but on
 * some GPUs it draws black boxes, so the widths are worked out here and set on the shapes.)
 */
function useUnitsPerPixel(svg: { current: SVGSVGElement | null }, worldWidth: number, worldHeight: number): number {
  const [unit, setUnit] = useState(worldWidth / 800);
  useLayoutEffect(() => {
    const el = svg.current;
    if (!el) return;
    // the whole of the part shown is fitted into the box, so the tighter direction sets the scale
    const measure = () => { if (el.clientWidth > 0 && el.clientHeight > 0) setUnit(Math.max(worldWidth / el.clientWidth, worldHeight / el.clientHeight)); };
    measure();
    const observer = new ResizeObserver(measure);
    observer.observe(el);
    return () => observer.disconnect();
  }, [worldWidth, worldHeight]);
  return unit;
}

/** A board's lands are those whose id starts with its name (A1..A8 and its ocean A0); this is the rectangle around them, with a margin. */
function boardBounds(staticView: StaticView, board: string): { x: number; y: number; width: number; height: number } | null {
  const corners = staticView.spaces.filter(s => s.id.startsWith(board)).flatMap(s => s.corners);
  if (corners.length === 0) return null;
  const xs = corners.map(c => c.x);
  const ys = corners.map(c => c.y);
  const margin = 0.04 * Math.max(Math.max(...xs) - Math.min(...xs), Math.max(...ys) - Math.min(...ys));
  return { x: Math.min(...xs) - margin, y: Math.min(...ys) - margin, width: Math.max(...xs) - Math.min(...xs) + 2 * margin, height: Math.max(...ys) - Math.min(...ys) + 2 * margin };
}

/** Where to write each board's letter: the middle of its lands. */
function boardCentres(staticView: StaticView): { board: string; x: number; y: number }[] {
  return staticView.setup.boards.flatMap(board => {
    const b = boardBounds(staticView, board);
    return b ? [{ board, x: b.x + b.width / 2, y: b.y + b.height / 2 }] : [];
  });
}

/** The island as seen after turning it: every position turned about the middle. Pictures and writing are placed at these, so they stay upright. */
function turned(staticView: StaticView, view: GameView, degrees: number): { staticView: StaticView; view: GameView } {
  if (degrees === 0) return { staticView, view };
  const w = staticView.worldBounds;
  const middle = { x: w.x + w.width / 2, y: w.y + w.height / 2 };
  const turn = <T extends { x: number; y: number }>(p: T): T => ({ ...p, ...turnPoint(p, middle, degrees) });
  // the rectangle that holds the turned world's corners
  const corners = [{ x: w.x, y: w.y }, { x: w.x + w.width, y: w.y }, { x: w.x + w.width, y: w.y + w.height }, { x: w.x, y: w.y + w.height }].map(c => turnPoint(c, middle, degrees));
  const xs = corners.map(c => c.x), ys = corners.map(c => c.y);
  const width = Math.max(...xs) - Math.min(...xs), height = Math.max(...ys) - Math.min(...ys);
  return {
    staticView: {
      ...staticView,
      worldBounds: { ...w, x: middle.x - width / 2, y: middle.y - height / 2, width, height },
      spaces: staticView.spaces.map(s => ({ ...s, corners: s.corners.map(turn), nameLocation: turn(s.nameLocation) })),
    },
    view: { ...view, spaces: view.spaces.map(s => ({ ...s, tokens: s.tokens.map(turn) })) },
  };
}

// How far this tab has the board turned, in degrees clockwise (kept for the tab, so players, and one person's several tabs, each have their own).
const LOCK_KEY = 'si:board-locked';
const ANGLE_KEY = 'si:board-degrees';
function savedAngle(): number {
  try { return ((Number(sessionStorage.getItem(ANGLE_KEY)) % 360) + 360) % 360 || 0; } catch { return 0; }
}

export function Island({ staticView: unturned, view: liveView, log: liveLog, options, hovered, hoveredSource, moves, selected, onSelect, disabled, pictures, onChoose, focusBoard = null, countStyle = 'numbers', held = false, rotationStep = 60 }: Props) {
  const seen = useRef({ view: liveView, log: liveLog }); // what the island shows: the latest, or while something is held, what it showed before
  if (!held) seen.current = { view: liveView, log: liveLog };
  const unturnedView = seen.current.view, log = seen.current.log;
  const [angle, setAngle] = useState(savedAngle);
  const [locked, setLocked] = useState(() => { try { return sessionStorage.getItem(LOCK_KEY) === '1'; } catch { return false; } });
  const toggleLock = () => {
    setLocked(!locked);
    try { sessionStorage.setItem(LOCK_KEY, locked ? '0' : '1'); } catch { /* a refresh unlocks the board */ }
  };
  const rotate = (by: number) => {
    if (locked) return;
    const next = (((angle + by) % 360) + 360) % 360;
    setAngle(next);
    try { sessionStorage.setItem(ANGLE_KEY, String(next)); } catch { /* a refresh shows the board unturned */ }
  };
  const { staticView, view } = turned(unturned, unturnedView, angle);
  const effects = useEffects(unturnedView.spaces, log, unturned.spaces);
  const middle = { x: unturned.worldBounds.x + unturned.worldBounds.width / 2, y: unturned.worldBounds.y + unturned.worldBounds.height / 2 };
  const onTheWay = arriving(effects);
  const world = staticView.worldBounds;
  const tile = unturned.worldBounds.width / TILES_ACROSS; // the terrain pictures and board letters keep their size however the board is turned
  const fitted = focusBoard ? boardBounds(staticView, focusBoard) ?? world : world;
  const { bySpace, byToken } = boardOptions(options);
  const tokensBySpace = new Map(view.spaces.map(s => [s.id, s.tokens]));
  // what is drawn: a piece still on its way to a land is left off it until it arrives
  const drawn = new Map<string, TokenView[]>();
  for (const space of staticView.spaces)
    drawn.set(space.id, (tokensBySpace.get(space.id) ?? []).flatMap(all => {
      const count = all.count - (onTheWay.get(`${space.id}|${all.image}`) ?? 0);
      onTheWay.set(`${space.id}|${all.image}`, Math.max(0, -count)); // (what is left over belongs to another piece with this picture)
      return 0 < count ? [{ ...all, count }] : [];
    }));
  const svg = useRef<SVGSVGElement>(null);
  const panZoom = usePanZoom(svg, fitted, `${focusBoard} ${angle}`, locked);
  const { x, y, width, height } = panZoom.box;
  const pixel = useUnitsPerPixel(svg, width, height);
  const boardLabels = staticView.setup.boards.length > 1 ? boardCentres(staticView) : [];
  const [drag, setDrag] = useState<Drag | null>(null);
  const [over, setOver] = useState<string | null>(null); // the land the pointer is over while a move is being made
  // Dragging something from the spirit panel (presence, a power) onto a land reports which land it is over, since the pointer is not on the island's own handlers.
  useEffect(() => {
    const on = (e: Event) => setOver((e as CustomEvent<string | null>).detail);
    window.addEventListener('island-over', on);
    return () => window.removeEventListener('island-over', on);
  }, []);

  // Once a start is picked, every land its moves can reach is known. Pointing at an action (a card, an innate power) shows
  // the lands it could target as well, without picking it.
  const reachFrom = selected ?? hoveredSource;
  const reach = reachFrom ? destinationsOf(moves.get(reachFrom) ?? []) : new Map<string, OptionView>();
  const destinations = selected ? reach : new Map<string, OptionView>(); // only a picked start can be clicked through to a land
  const overMove = over ? destinations.get(over) : undefined;
  const shown = overMove ?? hovered; // what the island shows the effect of: the land the pointer is over, or the hovered button
  const hoveredSpaces = new Set(spacesOf(shown));
  const arrow = moveArrow(shown, staticView, view);
  // A land's highlight is drawn a few pixels inside its corners (as the desktop app does), so only the land changes and its borders stay as they were.
  const inside = (sp: SpaceGeometry) => insetPolygon(sp.corners, pixel * 5).map(c => `${c.x},${c.y}`).join(' ');
  const stacks = staticView.spaces.flatMap(space => (drawn.get(space.id) ?? []).filter(t => 1 < t.count).map(t => ({ space, t })));
  const targetSpace = over && destinations.has(over) ? staticView.spaces.find(sp => sp.id === over) : undefined;

  const choose = (o: OptionView) => { if (!disabled) onChoose(o.id); };

  // ---- dragging a token: press on it, move, release on a land it can reach. A press and release without moving is a click,
  // ---- which leaves it picked (or puts it down if it already was), so the destination can be clicked instead.
  const toSvg = (e: PointerEvent) => {
    const el = svg.current!;
    const point = el.createSVGPoint();
    point.x = e.clientX;
    point.y = e.clientY;
    const matrix = el.getScreenCTM();
    const at = matrix ? point.matrixTransform(matrix.inverse()) : point;
    return { x: at.x, y: at.y };
  };
  const landUnder = (e: PointerEvent) =>
    document.elementFromPoint(e.clientX, e.clientY)?.closest('[data-space]')?.getAttribute('data-space') ?? null;

  const beginDrag = (e: PointerEvent, source: SourceKey, token: TokenView, space: SpaceGeometry) => {
    if (disabled) return;
    e.preventDefault();
    e.stopPropagation(); // moving a token, not the board
    (e.currentTarget as Element).setPointerCapture?.(e.pointerId); // keep hearing about the pointer when it leaves the token
    setDrag({ source, token, space, wasSelected: selected === source, startX: e.clientX, startY: e.clientY, moved: false, at: toSvg(e) });
    onSelect(source);
  };
  // The pointer can report several times a frame; only the newest position is drawn, once per frame.
  const frame = useRef(0);
  const latest = useRef<PointerEvent | null>(null);
  useEffect(() => () => cancelAnimationFrame(frame.current), []);
  const dragTo = (e: PointerEvent) => {
    if (!drag) return;
    latest.current = e;
    if (frame.current) return;
    frame.current = requestAnimationFrame(() => {
      frame.current = 0;
      const last = latest.current;
      if (!last) return;
      setDrag(d => {
        if (!d) return d;
        const moved = d.moved || Math.hypot(last.clientX - d.startX, last.clientY - d.startY) > 5;
        return { ...d, moved, at: toSvg(last) };
      });
      setOver(landUnder(last));
    });
  };
  const endDrag = (e: PointerEvent) => {
    if (!drag) return;
    cancelAnimationFrame(frame.current);
    frame.current = 0;
    latest.current = null;
    const finished = drag;
    setDrag(null);
    setOver(null);
    // (judged from where the pointer is released: a quick flick can end before the first frame has marked the drag as moved)
    if (finished.moved || Math.hypot(e.clientX - finished.startX, e.clientY - finished.startY) > 5) {
      const land = landUnder(e);
      const move = land ? destinations.get(land) : undefined;
      if (move) choose(move);
      else onSelect(null); // dropped somewhere it cannot go: put it down
    } else if (finished.wasSelected) onSelect(null); // clicked a token that was already picked: put it down
  };

  return (
    <>
    <button type="button" class="rotate-board lock-board" onClick={toggleLock} aria-pressed={locked} aria-label={locked ? 'Unlock the board' : 'Lock the board'}
      title={locked ? 'The board is locked: it cannot be moved, zoomed, fitted or rotated. Click to unlock it' : 'Lock the board so it cannot be moved, zoomed, fitted or rotated'}>
      <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
        <rect x="5" y="11" width="14" height="10" rx="2" />
        {locked ? <path d="M8 11V7a4 4 0 0 1 8 0v4" /> : <path d="M8 11V7a4 4 0 0 1 7.5-2" />}
      </svg>
    </button>
    <button type="button" class="rotate-board rotate-ccw" disabled={locked} onClick={() => rotate(-rotationStep)} title={`Rotate the board ${rotationStep} degrees counter-clockwise`} aria-label="Rotate the board counter-clockwise">
      <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
        <path d="M4 12a8 8 0 1 0 2.34-5.66L4 8.5" />
        <path d="M4 3.5v5h5" />
      </svg>
    </button>
    <button type="button" class="rotate-board rotate-cw" disabled={locked} onClick={() => rotate(rotationStep)} title={`Rotate the board ${rotationStep} degrees clockwise`} aria-label="Rotate the board clockwise">
      <svg viewBox="0 0 24 24" width="18" height="18" aria-hidden="true" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
        <path d="M20 12a8 8 0 1 1-2.34-5.66L20 8.5" />
        <path d="M20 3.5v5h-5" />
      </svg>
    </button>
    {panZoom.changed && <button type="button" class="fit-board" disabled={locked} onClick={panZoom.reset} title="Show the board as it was before moving or zooming it">Fit</button>}
    <svg
      ref={svg} class={['island', drag?.moved ? 'dragging' : ''].join(' ')} viewBox={`${x} ${y} ${width} ${height}`} role="img" aria-label="The island"
      onPointerDown={panZoom.onPointerDown} onClickCapture={panZoom.onClickCapture}
      onPointerMove={e => { if (drag) dragTo(e); else panZoom.onPointerMove(e); }}
      onPointerUp={e => { panZoom.onPointerUp(e); endDrag(e); }} onPointerCancel={e => { panZoom.onPointerCancel(e); setDrag(null); setOver(null); }}
    >
      <defs>
        {pictures && terrainPicture.map(([, name]) => (
          <pattern key={name} id={`terrain-${name}`} patternUnits="userSpaceOnUse" width={tile} height={tile}>
            <image href={`/img/terrain/terrain_${name}.jpg`} width={tile} height={tile} preserveAspectRatio="none" />
          </pattern>
        ))}
        {/* The glow behind presence on a sacred site: bright gold in the middle, fading to nothing at the edge. */}
        <radialGradient id="sacred-glow">
          <stop offset="0%" stop-color="#ffd23f" stop-opacity="0.95" />
          <stop offset="55%" stop-color="#ffc400" stop-opacity="0.75" />
          <stop offset="100%" stop-color="#ffc400" stop-opacity="0" />
        </radialGradient>
      </defs>
      {/* With several boards, each one's letter is written large and faint under its lands, so it is clear which is which. */}
      {boardLabels.map(l => (
        <text key={l.board} x={l.x} y={l.y} class="board-label" font-size={unturned.worldBounds.width / 6} text-anchor="middle" dominant-baseline="central">{l.board}</text>
      ))}
      {staticView.spaces.map(space => {
        const option = bySpace.get(space.id);
        const destination = destinations.get(space.id);
        const reachable = reach.has(space.id);
        const onClick = option ? () => choose(option) : destination ? () => choose(destination) : selected ? () => onSelect(null) : undefined;
        return (
          <g key={space.id} data-space={space.id}>
            <polygon
              points={space.corners.map(c => `${c.x},${c.y}`).join(' ')}
              fill={pictures && pictureOf(space.terrain) ? `url(#terrain-${pictureOf(space.terrain)})` : fillOf(space.terrain)}
              stroke-width={pixel * (reachable || option ? 4 : hoveredSpaces.has(space.id) ? 5 : 1.5)}
              class={['space', option ? 'choosable' : '', reachable ? 'destination' : '', hoveredSpaces.has(space.id) ? 'hovered' : ''].join(' ')}
              onClick={onClick}
              onPointerEnter={selected ? () => setOver(space.id) : undefined}
              onPointerLeave={selected && !drag ? () => setOver(null) : undefined}
            >
              {!selected && <title>{option ? `${space.id} (${space.terrain}) - choose` : `${space.id} (${space.terrain})`}</title>}
            </polygon>
            <text class="space-name" x={space.nameLocation.x} y={space.nameLocation.y} font-size={space.tokenSize * 0.45}>{space.id}</text>
          </g>
        );
      })}
      {/* The borders, just above the lands (and below everything else, so no piece or chip is cut by one): a light band with a dark line in it, so the divide shows between lands whose pictures are alike (jungle next to jungle). */}
      <g class="borders" pointer-events="none">
        {staticView.spaces.map(space => <polygon key={`h${space.id}`} class="border-halo" points={space.corners.map(c => `${c.x},${c.y}`).join(' ')} stroke-width={pixel * 4} />)}
        {staticView.spaces.map(space => <polygon key={`l${space.id}`} class="border-line" points={space.corners.map(c => `${c.x},${c.y}`).join(' ')} stroke-width={pixel * 1.5} />)}
      </g>
      {/* The chips under stacked pieces, above every land and below every piece, so each piece stands on its chips and no neighbouring land covers them. */}
      {countStyle === 'chips' && (
        <g class="chips-layer" pointer-events="none">
          {[...stacks].sort((a, b) => a.t.y - b.t.y).map(({ space, t }) => ( // (the ones lower on the screen last, over those above them)
            <Chips key={`${space.id}|${t.id}`} count={t.count} x={t.x} y={t.y + space.tokenSize * CHIP_RISE} width={space.tokenSize * (CHIP_WIDTH[t.image] ?? 1)} thick={space.tokenSize * 0.07 + pixel} />
          ))}
        </g>
      )}
      {/* Every piece on the island, from the top of the screen to the bottom, so where they overlap the lower one is drawn last, over the higher: it looks nearer. */}
      {staticView.spaces.flatMap(space => (drawn.get(space.id) ?? []).map(t => ({ space, t }))).sort((a, b) => a.t.y - b.t.y).map(({ space, t }) => {
        const source = tokenSource(space.id, t.id);
        const chooses = byToken.get(tokenKey(space.id, t.id));
        const movable = !chooses && moves.has(source);
        return (
          <g key={`${space.id}|${t.id}`} data-space={space.id}>
            <Token
              token={t} space={space} option={chooses} choose={choose}
              movable={movable} selected={selected === source} quiet={selected !== null}
              onPointerDown={movable ? e => beginDrag(e, source, t, space) : undefined}
            />
          </g>
        );
      })}
      {/* The lands that can be chosen or dropped on, outlined above the borders (a green wash for where a token, presence or power can go). */}
      {staticView.spaces.filter(sp => reach.has(sp.id) || bySpace.has(sp.id) || hoveredSpaces.has(sp.id)).map(sp => (
        <polygon
          key={`m${sp.id}`} points={inside(sp)} stroke-width={pixel * 2.5} pointer-events="none"
          stroke-dasharray={hoveredSpaces.has(sp.id) ? undefined : `${pixel * 7} ${pixel * 5}`}
          class={['mark', bySpace.has(sp.id) ? 'choosable' : '', reach.has(sp.id) ? 'destination' : '', hoveredSpaces.has(sp.id) ? 'hovered' : ''].join(' ')}
        />
      ))}
      {/* The land a drag would drop on right now, above the borders: a red wash and a thick red outline. */}
      {targetSpace && <polygon class="target-over" points={inside(targetSpace)} stroke-width={pixel * 3} pointer-events="none" />}
      <EffectsLayer effects={effects} geometry={unturned.spaces} place={p => turnPoint(p, middle, angle)} />
      {/* How many pieces are stacked (x2), when written: written last, over everything, so no other piece or border covers it or cuts it off. */}
      <g class="counts" pointer-events="none">
        {countStyle === 'numbers'
          ? stacks.map(({ space, t }) => (
            <Badge key={`${space.id}|${t.id}`} x={t.x + space.tokenSize * 0.375} y={t.y - space.tokenSize * 0.375} text={`x${t.count}`} size={space.tokenSize * 0.3} />
          ))
          : null /* (chips are drawn under the pieces, above) */}
      </g>
      {arrow && <Arrow from={arrow.from} to={arrow.to} size={arrow.size} width={pixel * 4} />}
      {drag?.moved && (
        <g class="ghost">
          <Token token={{ ...drag.token, x: drag.at.x, y: drag.at.y }} space={drag.space} option={undefined} choose={choose} movable={false} selected={false} quiet flat />
        </g>
      )}
    </svg>
    </>
  );
}

interface Point { x: number; y: number }

const centre = (space: SpaceGeometry): Point => ({
  x: space.corners.reduce((sum, c) => sum + c.x, 0) / space.corners.length,
  y: space.corners.reduce((sum, c) => sum + c.y, 0) / space.corners.length,
});

/**
 * Where a hovered move would go, as an arrow: from the token (or the middle of its land) to the middle of the destination.
 * A move that does not start and end on the island (presence from a track, or back from the destroyed pile) has none.
 */
function moveArrow(option: OptionView | null, staticView: StaticView, view: GameView): { from: Point; to: Point; size: number } | null {
  const target = option?.target;
  if (!target || target.kind !== 'move' || !target.space || !target.toSpace) return null;
  const from = staticView.spaces.find(s => s.id === target.space);
  const to = staticView.spaces.find(s => s.id === target.toSpace);
  if (!from || !to || from.id === to.id) return null;
  const token = view.spaces.find(s => s.id === from.id)?.tokens.find(t => t.id === target.token);
  return { from: token ? { x: token.x, y: token.y } : centre(from), to: centre(to), size: from.tokenSize };
}

/** A line with a head, drawn over the island. Sized from the token size, because the island is drawn in its own small units. */
function Arrow({ from, to, size, width }: { from: Point; to: Point; size: number; width: number }) {
  const dx = to.x - from.x, dy = to.y - from.y;
  const length = Math.hypot(dx, dy);
  if (length === 0) return null;
  const ux = dx / length, uy = dy / length; // along the arrow
  const head = size * 0.7;
  const base = { x: to.x - ux * head, y: to.y - uy * head };
  const points = [
    `${to.x},${to.y}`,
    `${base.x - uy * head * 0.45},${base.y + ux * head * 0.45}`,
    `${base.x + uy * head * 0.45},${base.y - ux * head * 0.45}`,
  ].join(' ');
  return (
    <g class="arrow">
      <line x1={from.x} y1={from.y} x2={base.x} y2={base.y} stroke-width={width} />
      <polygon points={points} />
    </g>
  );
}

interface TokenProps {
  token: TokenView;
  space: SpaceGeometry;
  /** Set when clicking the token chooses an option. */
  option: OptionView | undefined;
  choose(o: OptionView): void;
  /** Set when the token is where a move can start: it can be picked up (clicked, or dragged to a land). */
  movable: boolean;
  selected: boolean;
  /** Draw no tooltip: while a token is picked up, tooltips would come and go as the pointer crosses lands. */
  quiet?: boolean;
  /** The copy that follows a drag: the picture if it is plain, but no colour filter (presence is a plain disc in its colour). */
  flat?: boolean;
  onPointerDown?: (e: PointerEvent) => void;
}

function Token({ token, space, option, choose, movable, selected, quiet, flat, onPointerDown }: TokenProps) {
  const r = space.tokenSize / 2;
  const url = isPresence(token.image) ? (presenceImageUrl(token.image) ?? (flat ? null : PRESENCE_IMAGE)) : tokenImageUrl(token.image);
  const small = space.tokenSize * 0.3; // the size of the badges and counts
  const title = `${token.label}${token.count > 1 ? ` x${token.count}` : ''}${token.strife > 0 ? ` (strife ${token.strife})` : ''}`;
  return (
    <g
      class={['token', option ? 'choosable' : '', movable ? 'movable' : '', selected ? 'selected' : '', `on-${pictureOf(space.terrain) ?? 'other'}`].join(' ')}
      onClick={option ? () => choose(option) : undefined} onPointerDown={onPointerDown}
    >
      {!quiet && <title>{title}</title>}
      {url ? <Picture token={token} url={url} r={r} small={small} /> : <Circle token={token} r={r} />}
      {0 < token.strife && url && (
        <image href={STRIFE_IMAGE} x={token.x - r} y={token.y - r} width={r * 0.9} height={r * 0.9} />
      )}
      {token.badge && url && <Badge x={token.x + r * 0.55} y={token.y + r * 0.7} text={token.badge} size={small} health />}
    </g>
  );
}

/** How big a piece's picture is drawn, as a share of its normal size, for pictures that fill more of their square than the others. (The ring round it, which is also what is clicked, stays the same.) */
const PICTURE_SCALE: Record<string, number> = { Blight: 0.75 };

/** A token's picture, with a glow behind it for a sacred site and (when it is an option) a ring to click. */
function Picture({ token, url, r, small }: { token: TokenView; url: string; r: number; small: number }) {
  const presence = isPresence(token.image);
  const half = r * (PICTURE_SCALE[token.image] ?? 1); // half the picture's width
  return (
    <>
      {token.sacredSite && <Glow x={token.x} y={token.y} r={r} />}
      {/* A dark ring under the bright ones, so they show on any terrain picture (orange on sand). */}
      <circle class="ring-halo" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.17} />
      <circle class="ring-choose" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.08} stroke-dasharray={`${r * 0.5} ${r * 0.35}`} />
      <circle class="ring-move" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.08} stroke-dasharray={`${r * 0.5} ${r * 0.35}`} />
      <image
        href={url} x={token.x - half} y={token.y - half} width={half * 2} height={half * 2}
        style={presence && !presenceImageUrl(token.image) ? { filter: `hue-rotate(${presenceHue(token.image)}deg)` } : undefined}
      />
      {presence && (
        <text class="presence-label" x={token.x} y={token.y} font-size={small * 0.9} stroke-width={small * 0.3} text-anchor="middle" dominant-baseline="central">{token.label}</text>
      )}
    </>
  );
}

/** The glow of a sacred site: a soft golden disc, bigger than the token, behind it. */
function Glow({ x, y, r }: { x: number; y: number; r: number }) {
  return <circle class="sacred-glow" cx={x} cy={y} r={r * 1.8} fill="url(#sacred-glow)" pointer-events="none" />;
}

/** What is drawn for a token that has no picture. */
function Circle({ token, r }: { token: TokenView; r: number }) {
  // Shrink long labels so they stay inside the circle.
  const size = Math.min(r * 0.8, (r * 3) / Math.max(token.label.length, 1));
  const fill = isPresence(token.image) ? `hsl(${presenceHue(token.image)} 85% 30%)` : colourOf(token.image, 72);
  return (
    <>
      {token.sacredSite && <Glow x={token.x} y={token.y} r={r} />}
      <circle cx={token.x} cy={token.y} r={r} fill={fill} stroke="#444" stroke-width={r * 0.08} />
      {/* A dark ring under the bright ones, so they show on any terrain picture (orange on sand). */}
      <circle class="ring-halo" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.17} />
      <circle class="ring-choose" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.08} stroke-dasharray={`${r * 0.5} ${r * 0.35}`} />
      <circle class="ring-move" cx={token.x} cy={token.y} r={r * 1.1} fill="none" stroke-width={r * 0.08} stroke-dasharray={`${r * 0.5} ${r * 0.35}`} />
      <text x={token.x} y={token.y} font-size={size} text-anchor="middle" dominant-baseline="central">{token.label}</text>
    </>
  );
}

/** A small number on a token (its health, or how many are stacked): outlined text, with no box, like the numbers on the energy coins. */
function Badge({ x, y, text, size, health }: { x: number; y: number; text: string; size: number; health?: boolean }) {
  return (
    <text
      class={health ? 'badge-text health' : 'badge-text'} x={x} y={y} font-size={size * 1.15} stroke-width={size * 0.4}
      text-anchor="middle" dominant-baseline="central"
    >{text}</text>
  );
}
