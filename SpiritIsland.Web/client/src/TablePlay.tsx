import { useQuestionAlerts } from './alerts';
import { GameScreen } from './GameScreen';
import { useTable } from './table';
import { leaveTableScreen } from './tables';

/** A seat at a started table: the game screen, driven by the table's own state (see table.ts). */
export function TablePlay({ tableId, token }: { tableId: string; token: string }) {
  const [state, actions, extra] = useTable( tableId, token, leaveTableScreen );
  useQuestionAlerts(extra.table?.questions.length ?? 0);
  return <GameScreen state={state} actions={actions} extra={extra} />;
}
