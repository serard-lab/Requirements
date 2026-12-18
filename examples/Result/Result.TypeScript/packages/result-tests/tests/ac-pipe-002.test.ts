import { test } from "vitest";
import { PendingTypedResult, TypedResult } from "@rac-local/result";
import { AC_PIPE_002 } from "@rac-local/result-requirements";
import { expectThat, length, sample, withEverySample } from "./samples.ts";

test(AC_PIPE_002.id, async () => {
  await withEverySample(1, async (t) => {
    const mapper = (value: unknown) => length(value);
    const binder = (value: unknown) =>
      length(value) > 2
        ? TypedResult.success<number, string>(1)
        : TypedResult.failure<number, string>("short");
    const recovery = (failure: string) => sample(t, failure.length + 10);
    for (const input of [
      TypedResult.success<unknown, string>(sample(t, 1)),
      TypedResult.success<unknown, string>(sample(t, 1000)),
      TypedResult.failure<unknown, string>("e"),
    ]) {
      const pending = () => new PendingTypedResult(Promise.resolve(input));
      expectThat(
        AC_PIPE_002,
        (await pending().mapAsync(mapper)).equals(input.map(mapper)),
      );
      expectThat(
        AC_PIPE_002,
        (await pending().mapAwaitAsync(async (value) => mapper(value))).equals(
          input.map(mapper),
        ),
      );
      expectThat(
        AC_PIPE_002,
        (await pending().bindAsync(binder)).equals(input.bind(binder)),
      );
      expectThat(
        AC_PIPE_002,
        (await pending().bindAwaitAsync(async (value) => binder(value))).equals(
          input.bind(binder),
        ),
      );
      expectThat(
        AC_PIPE_002,
        (await pending().thenAsync(binder)).equals(input.bind(binder)),
      );
      expectThat(
        AC_PIPE_002,
        (await pending().recoverAsync(recovery)).equals(
          input.recover(recovery),
        ),
      );
      const sync: unknown[] = [];
      const async: unknown[] = [];
      const expected = input
        .tap((v) => sync.push(v))
        .tapError((e) => sync.push(e));
      const actual = await pending()
        .tapAsync((v) => async.push(v))
        .tapErrorAsync((e) => async.push(e));
      expectThat(
        AC_PIPE_002,
        actual.equals(expected) && sync.join() === async.join(),
      );
      const describe = [
        (v: unknown) => `ok ${String(v)}`,
        (e: string) => `failed ${e}`,
      ] as const;
      expectThat(
        AC_PIPE_002,
        (await pending().matchAsync(...describe)) === input.match(...describe),
      );
    }
  });
});
