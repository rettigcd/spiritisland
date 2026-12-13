import { useEffect, useMemo, useState } from 'preact/hooks';
import type { GameActions, GameState } from './game';
import type { OptionView } from './api/model';
import { Island } from './Island';
import { describeSource, isAction, movesBySource, spiritDestinationsOf } from './moves';
import type { SourceKey } from './moves';
import { LogPanel } from './LogPanel';
import { Menu } from './Menu';
import { CHOICES_HEIGHT, Resizer, SIDE_WIDTH, useStoredSize } from './Resizer';
import { DecisionPanel } from './DecisionPanel';
import { PEEK_HINT, SpiritPanel } from './SpiritPanel';
import { Hint } from './hints';
import { useFavicon } from './favicon';
import { StatusBar } from './StatusBar';
import { SoloPhaseBar, TableBar } from './TableBar';
import type { TableExtra } from './table';
import { setSoundEnabled, soundEnabled } from './alerts';
import { savedSpeed, saveSpeed } from './animationSpeed';
import type { Speed } from './animationSpeed';
import { OptionsDialog } from './OptionsDialog';
import { NoticeDialog, useNotices } from './Notices';
import { ElementPopup } from './ElementPopup';
import { ConfirmDeck, Decks } from './Decks';
import { savedRotationStep, saveRotationStep } from './rotationStep';
import type { RotationStep } from './rotationStep';
import { savedCountStyle, saveCountStyle } from './countStyle';
import type { CountStyle } from './countStyle';
import { spreadPresenceHues } from './images';
import { playNoSeatInThisTab, seatsAt } from './tables';

/** `extra` is set at a multiplayer table: who is done, the side channel for questions, and no "replay" (a table's game is made in its lobby). */
export function GameScreen({ state, actions, extra }: { state: GameState; actions: GameActions; extra?: TableExtra }) {
  const [hovered, setHovered] = useState<OptionView | null>(null);
  const [sideWidth, setSideWidth] = useStoredSize(SIDE_WIDTH);
  const [choicesHeight, setChoicesHeight] = useStoredSize(CHOICES_HEIGHT);
  const [logOpen, setLogOpen] = useState(false);
  // Lands drawn with their terrain's picture or a flat colour: remembered between visits (pictures unless the player turned them off)
  const [landPictures, setLandPictures] = useState(() => { try { return localStorage.getItem('landPictures') !== 'off'; } catch { return true; } });
  const chooseLandPictures = (next: boolean) => {
    setLandPictures(next);
    try { localStorage.setItem('landPictures', next ? 'on' : 'off'); } catch { /* it just is not remembered */ }
  };
  // With several boards the island can fill the screen with the player's own board or show the whole island.
  // Which part of the island fills the screen: the player's own board, every board, or one board by name.
  const [sound, setSound] = useState(soundEnabled);
  const chooseSound = (on: boolean) => { setSoundEnabled(on); setSound(on); };
  const [speed, setSpeed] = useState(savedSpeed);
  const changeSpeed = (next: Speed) => { saveSpeed(next); setSpeed(next); };
  const [optionsOpen, setOptionsOpen] = useState(false);
  const [rotationStep, setRotationStep] = useState(savedRotationStep);
  const chooseRotationStep = (next: RotationStep) => { saveRotationStep(next); setRotationStep(next); };
  const notices = useNotices(state.response ? `${state.response.gameId}:${state.response.view.viewerSpiritId}` : null, state.response?.log ?? []);
  const [countStyle, setCountStyle] = useState(savedCountStyle);
  const chooseCountStyle = (next: CountStyle) => { saveCountStyle(next); setCountStyle(next); };
  const [picked, setPicked] = useState<SourceKey | null>(null); // where the move or action being made starts, once the player has picked it
  const [pointedAt, setPointedAt] = useState<SourceKey | null>(null); // the action the pointer is on: what it could target is shown
  const { response, staticView, busy } = state;

  const [confirmDeck, setConfirmDeck] = useState<string | null>(null); // the deck the player chose, asked about before it is drawn from

  // Whatever was picked belongs to the decision it was picked in.
  useEffect(() => { setPicked(null); setPointedAt(null); setConfirmDeck(null); }, [response]);
  // Escape puts a picked token down.
  useEffect(() => {
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setPicked(null); };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, []);

  const boards = staticView?.setup.boards ?? [];
  const myBoard = extra?.table ? boards[extra.table.yourSeat] ?? null : null; // seat n sits at the nth board
  const focusBoard = boards.length < 2 ? null : myBoard;
  if (response && extra) spreadPresenceHues(response.view.spirits.map(s => s.id)); // (colours of the spirits at a table: see images.ts)
  const options = response?.decision?.options ?? [];
  const moves = useMemo(() => movesBySource(options), [response]);
  if (!response) return <main><p>Loading the game...</p></main>;
  const selected = picked !== null && moves.has(picked) ? picked : null;

  // Choosing a deck draws cards that can't be put back, so it is asked about first (whichever way it was chosen: the deck, or its button).
  const choose = (optionId: string) => {
    const target = options.find(o => o.id === optionId)?.target;
    if (target?.kind === 'deck' && target.deck) setConfirmDeck(target.deck);
    else void actions.choose(optionId);
  };

  // An action with one target is simply chosen (nothing to pick between); otherwise picking it shows what it could target.
  const pickSource = (source: SourceKey) => {
    const choices = moves.get(source) ?? [];
    if (isAction(source) && choices.length === 1 && choices[0]) choose(choices[0].id);
    else setPicked(source === selected ? null : source);
  };
  // The spirits the picked (or pointed at) action could target.
  const reachFrom = selected ?? pointedAt;
  const spiritReach = spiritDestinationsOf(reachFrom ? moves.get(reachFrom) ?? [] : []);
  // At a table the player sees only their own panel: the other spirits that something in this choice can target get badges beside it, as drop sites.
  const viewerId = response.view.viewerSpiritId;
  const otherTargets = [...new Set(options.map(o => o.target.toSpirit).filter((s): s is string => !!s && s !== viewerId))].map(id => ({
    id, name: response.view.spirits.find(s => s.id === id)?.name ?? id,
    reached: spiritReach.has(id), option: selected ? spiritReach.get(id) : undefined,
  }));

  // The game's number (its seed) with its spirit, board and adversary is all it takes to play the same game again.
  const setup = staticView?.setup;
  useFavicon(response.view.spirits.find(s => s.id === response.view.viewerSpiritId)?.name);
  const playAgain = () => {
    if (!setup || !window.confirm('Start this game again from the beginning? This game stays saved.')) return;
    void actions.start({
      spirit: response.view.viewerSpiritId, board: setup.boards[0] ?? 'A', seed: setup.seed,
      adversary: setup.adversary?.name, adversaryLevel: setup.adversary?.level ?? 0, commandTheBeasts: setup.commandTheBeasts,
      aspects: setup.aspects ?? undefined,
    });
  };

  const menu = (
        <Menu items={[
          { key: 'game', title: "The game's number and its seed: starting a game with the same spirit, board, adversary and seed plays it again",
            info: <>Game {response.gameId}{setup ? <> / Seed <strong>{setup.seed}</strong></> : null}</> },
          'separator',
          { label: 'Lobby', onSelect: actions.leave },
          ...(extra ? [] : [{ label: 'Replay game', title: 'Start this game again from the beginning (same seed)', disabled: !setup || state.busy, onSelect: playAgain }]),
          { label: 'Options', title: 'Animation speed, land backgrounds, how piece counts are shown and how far the rotate buttons turn the board', onSelect: () => setOptionsOpen(true) },
          ...(extra ? ['separator' as const,
            ...(extra.table && !extra.table.result ? [{ label: 'Leave: hand my seat over', title: 'Give your seat to somebody else; the game carries on', disabled: state.busy, onSelect: () => { if (window.confirm('Hand your seat over? You will get a link for the player who takes it, and you will leave the table.')) void extra.handOver(extra.table!.yourSeat); } }] : []),
            ...(response && 1 < seatsAt(response.gameId).length ? [{ label: 'Play another of my seats in this tab', title: 'This browser has more than one seat at this table', onSelect: () => playNoSeatInThisTab(response.gameId) }] : []),
            { label: 'Copy my seat link', title: 'A link that lets you play this seat on another device', onSelect: () => { void navigator.clipboard.writeText(extra.seatLink).catch(() => window.prompt('Copy this link:', extra.seatLink)); } },
            'separator' as const,
          ] : []),
          { label: 'Log', title: 'What has happened in this game', onSelect: () => setLogOpen(true) },
        ]} />
  );
  // the round and its phases on top, with the menu at their end; the status bar under them
  const status = <StatusBar view={response.view} adversary={setup?.adversary} />;

  return (
    <div class="game">
      {extra
        ? <TableBar extra={extra} busy={busy} onLeave={actions.leave} round={response.view.round} menu={menu} status={status} />
        : <SoloPhaseBar phase={response.view.phase} round={response.view.round} menu={menu} status={status} />}
      <Hint id={PEEK_HINT}>Long-press a power to see its details.</Hint>
      {optionsOpen && <OptionsDialog speed={speed} onSpeed={changeSpeed} landPictures={landPictures} onLandPictures={chooseLandPictures} countStyle={countStyle} onCountStyle={chooseCountStyle} rotationStep={rotationStep} onRotationStep={chooseRotationStep} sound={extra ? sound : undefined} onSound={chooseSound} onClose={() => setOptionsOpen(false)} />}
      {options.length > 0 && options.every(o => o.target.kind === 'element') && (
        <ElementPopup key={response.decision?.prompt} prompt={response.decision?.prompt ?? 'Choose an element'} options={options} busy={busy} onChoose={choose} />
      )}
      {notices.next && <NoticeDialog notice={notices.next} waiting={notices.waiting} onAcknowledge={notices.acknowledge} />}
      {confirmDeck && !notices.next && (
        <ConfirmDeck options={options} deck={confirmDeck} onCancel={() => setConfirmDeck(null)}
          onDraw={id => { setConfirmDeck(null); void actions.choose(id); }} />
      )}
      {logOpen && <LogPanel log={response.log} onClose={() => setLogOpen(false)} />}


      {state.notice && <p class="notice" role="status">{state.notice} <button type="button" onClick={actions.dismissMessages}>OK</button></p>}
      {state.error && <p class="error" role="alert">{state.error} <button type="button" onClick={actions.dismissMessages}>OK</button></p>}

      <div class="columns" style={{ '--side-width': `${sideWidth}px`, '--choices-height': `${choicesHeight}px` }}>
        <div class="main">
          <div class="island-wrap">
            {/* A strip above the board that is always there (empty when nothing is picked up), so showing the hint never moves the
                board while a token is being dragged, and nothing is laid over the board. */}
            <div class="move-hint-bar">
              {selected && (
                <p class="move-hint" role="status">
                  <span class="move-hint-text">{isAction(selected)
                    ? <>Using {describeSource(moves.get(selected) ?? [])}: click a highlighted land{spiritReach.size > 0 ? ' or the spirit' : ''}.{' '}</>
                    : <>Moving {describeSource(moves.get(selected) ?? [])}: click or drop on a highlighted land.{' '}</>}</span>
                  <button type="button" onClick={() => setPicked(null)}>Cancel</button>
                </p>
              )}
            </div>
            {staticView
              ? <Island staticView={staticView} view={response.view} log={response.log} options={options} hovered={hovered} hoveredSource={pointedAt} moves={moves} selected={selected} onSelect={setPicked} disabled={busy} pictures={landPictures} onChoose={choose} focusBoard={focusBoard} countStyle={countStyle} held={notices.next !== null} rotationStep={rotationStep} />
              : <p>Loading the board...</p>}
            <Decks options={options} busy={busy} onChoose={choose} />
          </div>
          <Resizer axis="y" setting={CHOICES_HEIGHT} size={choicesHeight} label="Resize the choices" onResize={setChoicesHeight} />
          <div class="choices">
            <DecisionPanel
              decision={response.decision} result={response.result} picks={state.picks} lockedPicks={state.lockedPicks} busy={busy}
              moves={moves} selected={selected} onSelect={setPicked} onPickSource={pickSource} onHoverSource={setPointedAt}
              onChoose={choose} onUndo={actions.undo} onRewind={actions.rewind} canRewind={response.canRewind} onHover={setHovered}
            />
          </div>
        </div>
        <Resizer axis="x" setting={SIDE_WIDTH} size={sideWidth} label="Resize the right column" onResize={setSideWidth} />
        <div class="side">
          {/* At a table a player sees only their own spirit's panel (the others' presence is on the island, their hands are hidden anyway). */}
          {response.view.spirits.filter(s => !extra || s.id === response.view.viewerSpiritId).map(s => (
            <SpiritPanel key={s.id} phase={response.view.phase} otherSpirits={extra ? otherTargets : undefined} spirit={s} info={staticView?.spirits.find(x => x.id === s.id)} isViewer={s.id === response.view.viewerSpiritId} options={options} moves={moves} selected={selected} onSelect={setPicked} onPickSource={pickSource} onHoverSource={setPointedAt}
              reached={spiritReach.has(s.id)} targetOption={selected ? spiritReach.get(s.id) : undefined} busy={busy} onChoose={choose} />
          ))}
        </div>
      </div>
    </div>
  );
}
