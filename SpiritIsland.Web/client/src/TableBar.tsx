import type { TableExtra } from './table';

/**
 * What a table adds to the game screen: who has finished the step and who it waits for, a note when this seat's action is waiting for another
 * spirit, and the side channel: the questions other spirits' actions left for this seat (or, once a spirit has taken too long, for the spirit it
 * would have asked).
 */
export function TableBar({ extra, busy }: { extra: TableExtra; busy: boolean }) {
  const table = extra.table;
  if (!table) return null;
  const waitingOn = table.menu.waitingOn.map(i => table.seats[i]?.name).filter((n): n is string => !!n);
  return (
    <div class="table-bar">
      <p class="table-seats" role="status">
        Step: <strong>{table.step}</strong>
        {' - '}
        {table.seats.map((s, i) => (
          <span key={i} class={i === table.yourSeat ? 'seat you' : 'seat'} title={s.spirit}>
            {s.name}{i === table.yourSeat ? ' (you)' : ''} {s.done ? '✓' : '…'}{' '}
          </span>
        ))}
        {extra.waiting && waitingOn.length > 0 && <span class="muted"> You are done: waiting for {waitingOn.join(', ')}.</span>}
      </p>
      {extra.waitingNote && <p class="notice" role="status">{extra.waitingNote}</p>}
      {table.questions.length > 0 && (
        <section class="panel questions" aria-label="Questions for you">
          <h2>Questions for you <span class="badge">{table.questions.length}</span></h2>
          {table.questions.map(q => {
            const asker = table.seats[q.askedBy];
            const forWhom = q.seat === table.yourSeat ? null : table.seats[q.seat];
            return (
              <div key={q.id} class="question">
                <p>
                  <strong>{asker?.name ?? 'Another spirit'}</strong>'s {q.action} needs {forWhom ? <>an answer for <strong>{forWhom.name}</strong> (who has taken too long)</> : 'your answer'}: {q.prompt}
                </p>
                <ul class="options">
                  {q.options.map(option => (
                    <li key={option}><button type="button" disabled={busy} onClick={() => void extra.answer(q.id, option)}>{option}</button></li>
                  ))}
                </ul>
              </div>
            );
          })}
        </section>
      )}
    </div>
  );
}
