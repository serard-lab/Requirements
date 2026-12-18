import { test } from "vitest";
import { ProbeBuilder, expectThat, rejected } from "./samples.ts";
import { AC_BUILD_007 } from "@rac-local/builder-requirements";

test(AC_BUILD_007.id, async () => {
  // C#'s cancelled token is an aborted signal, whose reason is a DOMException named AbortError.
  const cancelled = AbortSignal.abort();
  const builder = new ProbeBuilder();
  const caught = await rejected(() => builder.buildAsync(undefined, cancelled));
  expectThat(
    AC_BUILD_007,
    caught instanceof DOMException && caught.name === "AbortError",
  );
  expectThat(AC_BUILD_007, builder.calls.length === 0);
  // A built builder has nothing left to do: it returns its reference.
  await builder.buildAsync();
  const again = await builder.buildAsync(undefined, cancelled);
  expectThat(
    AC_BUILD_007,
    again.isSuccess && again.valueOrThrow() === builder.reference(),
  );
});
