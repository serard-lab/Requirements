import { test } from "vitest";
import { TypedResult, ValidatedResult } from "@rac-local/result";
import { AC_BIND_001 } from "@rac-local/result-requirements";
import { error, expectThat, same, sample, withEverySample } from "./samples.ts";

test(AC_BIND_001.id, async () => {
  await withEverySample(2, (t, u) => {
    const value = sample(t);
    const next = ValidatedResult.success(sample(u, 7));
    const stop = ValidatedResult.failure<unknown>(error(2));
    expectThat(
      AC_BIND_001,
      same(
        ValidatedResult.success(value).bind(() => next),
        next,
      ),
    );
    expectThat(
      AC_BIND_001,
      same(
        ValidatedResult.success(value).bind(() => stop),
        stop,
      ),
    );
    const received: unknown[] = [];
    ValidatedResult.success(value).bind((x) => {
      received.push(x);
      return next;
    });
    expectThat(AC_BIND_001, received.length === 1 && received[0] === value);

    const typed = TypedResult.success<unknown, string>(value);
    expectThat(
      AC_BIND_001,
      typed
        .bind(() => TypedResult.success(sample(u, 7)))
        .equals(TypedResult.success(sample(u, 7))),
    );
    expectThat(
      AC_BIND_001,
      typed
        .bind(() => TypedResult.failure("stop"))
        .equals(TypedResult.failure("stop")),
    );
  });
});
