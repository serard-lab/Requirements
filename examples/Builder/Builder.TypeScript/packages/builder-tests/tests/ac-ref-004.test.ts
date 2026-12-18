import { test } from "vitest";
import { Reference } from "@rac-local/builder";
import { expectThat, thrown } from "./samples.ts";
import { AC_REF_004 } from "@rac-local/builder-requirements";

test(AC_REF_004.id, async () => {
  // JavaScript runs a program on one thread: the 32 resolutions are tasks, which interleave.
  for (let round = 0; round < 20; round++) {
    const reference = new Reference<string>();
    const outcomes = await Promise.all(
      Array.from({ length: 32 }, async (_, index) => {
        await Promise.resolve();
        const value = `value-${index}`;
        return thrown(() => reference.resolve(value)) === undefined
          ? value
          : undefined;
      }),
    );
    const winners = outcomes.filter((outcome) => outcome !== undefined);
    expectThat(
      AC_REF_004,
      winners.length === 1 && reference.resolved() === winners[0],
    );
  }
});
