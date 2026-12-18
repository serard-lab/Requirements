import { test } from "vitest";
import {
  PendingValidatedResult,
  ValidatedResult,
  type ValidationError,
} from "@rac-local/result";
import { AC_PIPE_001 } from "@rac-local/result-requirements";
import {
  error,
  expectThat,
  length,
  same,
  sample,
  withEverySample,
} from "./samples.ts";

test(AC_PIPE_001.id, async () => {
  await withEverySample(1, async (t) => {
    const mapper = (value: unknown) => length(value);
    const binder = (value: unknown) =>
      length(value) > 2
        ? ValidatedResult.success(1)
        : ValidatedResult.failure<number>(error(3));
    const recovery = (errors: readonly ValidationError[]) =>
      sample(t, errors.length + 10);
    for (const input of [
      ValidatedResult.success<unknown>(sample(t, 1)),
      ValidatedResult.success<unknown>(sample(t, 1000)),
      ValidatedResult.failure<unknown>(error()),
    ]) {
      const pending = () => new PendingValidatedResult(Promise.resolve(input));
      expectThat(
        AC_PIPE_001,
        same(await pending().mapAsync(mapper), input.map(mapper)),
      );
      expectThat(
        AC_PIPE_001,
        same(
          await pending().mapAwaitAsync(async (value) => mapper(value)),
          input.map(mapper),
        ),
      );
      expectThat(
        AC_PIPE_001,
        same(await pending().bindAsync(binder), input.bind(binder)),
      );
      expectThat(
        AC_PIPE_001,
        same(
          await pending().bindAwaitAsync(async (value) => binder(value)),
          input.bind(binder),
        ),
      );
      expectThat(
        AC_PIPE_001,
        same(await pending().thenAsync(binder), input.bind(binder)),
      );
      expectThat(
        AC_PIPE_001,
        same(await pending().recoverAsync(recovery), input.recover(recovery)),
      );
      const sync: unknown[] = [];
      const async: unknown[] = [];
      const expected = input
        .tap((v) => sync.push(v))
        .tapError((e) => sync.push(e.length));
      const actual = await pending()
        .tapAsync((v) => async.push(v))
        .tapErrorAsync((e) => async.push(e.length));
      expectThat(
        AC_PIPE_001,
        same(actual, expected) && sync.join() === async.join(),
      );
      const describe = [
        (v: unknown) => `ok ${String(v)}`,
        (e: readonly ValidationError[]) => `failed ${e.length}`,
      ] as const;
      expectThat(
        AC_PIPE_001,
        (await pending().matchAsync(...describe)) === input.match(...describe),
      );
    }
  });
});
