import { chipsFor } from './countStyle';

/**
 * The chips under a stack of pieces, drawn like poker chips seen from a little above: the reds at the bottom, then the whites. A chip is `width`
 * across and `thick` thick (just enough to see the edge and count them). `x`, `y` is the middle of the top face of the top chip.
 */
export function Chips({ count, x, y, width, thick }: { count: number; x: number; y: number; width: number; thick: number }) {
  const { red, white } = chipsFor(count);
  const kinds = [...Array(red).fill('red'), ...Array(white).fill('white')] as ('red' | 'white')[]; // bottom first
  const r = width / 2, ry = r * 0.38;
  return (
    <g class="chips" role="img" aria-label={`${count} pieces: ${red} red chips and ${white} white chips on top of the one`}>
      {kinds.map((kind, i) => {
        const cy = y + (kinds.length - 1 - i) * thick; // the first is the lowest on the screen
        return <Chip key={i} kind={kind} cx={x} cy={cy} r={r} ry={ry} thick={thick} />;
      })}
    </g>
  );
}

const LOOK = {
  red: { top: '#d32f2f', side: '#8f1d1d', mark: '#fff', ring: '#ffd6d6' },
  white: { top: '#f7f7f4', side: '#bdbdb5', mark: '#c62828', ring: '#c9c9c0' },
};

function Chip({ kind, cx, cy, r, ry, thick }: { kind: 'red' | 'white'; cx: number; cy: number; r: number; ry: number; thick: number }) {
  const look = LOOK[kind];
  // the marks round the edge, on the half of the rim facing the viewer
  const marks = [0.22, 0.36, 0.5, 0.64, 0.78].map(f => {
    const a = Math.PI * f;
    return { x: cx + r * Math.cos(a), y: cy + ry * Math.sin(a) };
  });
  return (
    <g stroke="#222" stroke-width={r * 0.03} stroke-linejoin="round">
      <path d={`M ${cx - r} ${cy} v ${thick} a ${r} ${ry} 0 0 0 ${2 * r} 0 v ${-thick} z`} fill={look.side} />
      {marks.map((m, i) => <line key={i} x1={m.x} y1={m.y} x2={m.x} y2={m.y + thick} stroke={look.mark} stroke-width={r * 0.1} stroke-linecap="butt" />)}
      <ellipse cx={cx} cy={cy} rx={r} ry={ry} fill={look.top} />
      <ellipse cx={cx} cy={cy} rx={r * 0.7} ry={ry * 0.7} fill="none" stroke={look.ring} stroke-width={r * 0.05} stroke-dasharray={`${r * 0.18} ${r * 0.12}`} />
    </g>
  );
}
