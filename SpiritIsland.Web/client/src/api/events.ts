import { ACCESS_HEADER, savedToken } from './access';

/**
 * Listens to a server-sent event stream that says a lobby or a table changed (docs/web-multi-player/plan.md, step 6). The event carries no data
 * worth reading: `onChange` is called when the stream opens and on every change, and the caller fetches its own view. The browser's `EventSource`
 * cannot send the seat's token header, so the stream is read with `fetch`. If the stream drops it is opened again, waiting a little longer each time.
 *
 * @returns a function that stops listening.
 */
export function watchChanges(url: string, headers: Record<string, string>, onChange: () => void): () => void {
  const stop = new AbortController();
  let delay = 500;

  const run = async () => {
    while (!stop.signal.aborted) {
      try {
        const access = savedToken();
        const response = await fetch(url, { headers: { ...headers, ...(access ? { [ACCESS_HEADER]: access } : {}) }, signal: stop.signal });
        if (!response.ok || !response.body) throw new Error(`stream refused (${response.status})`);
        delay = 500; // connected: the next drop starts from a short wait again
        const reader = response.body.pipeThrough(new TextDecoderStream()).getReader();
        let pending = '';
        for (;;) {
          const { value, done } = await reader.read();
          if (done) break;
          pending += value;
          let end: number;
          while ((end = pending.indexOf('\n\n')) >= 0) { // a whole event (events end with a blank line)
            const event = pending.slice(0, end);
            pending = pending.slice(end + 2);
            if (event.includes('event: changed')) onChange();
          }
        }
      } catch {
        if (stop.signal.aborted) return;
      }
      // Dropped (or refused): wait, then open it again, and look at the state once in case a change was missed meanwhile.
      await new Promise(resolve => setTimeout(resolve, delay));
      delay = Math.min(delay * 2, 15000);
      if (!stop.signal.aborted) onChange();
    }
  };
  void run();
  return () => stop.abort();
}
