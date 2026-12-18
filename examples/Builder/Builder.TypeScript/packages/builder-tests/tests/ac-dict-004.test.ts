import { test } from "vitest";
import { NestedDictionaryBuilder, VisitedObjects } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat, rejected } from "./samples.ts";
import { AC_DICT_004 } from "@rac-local/builder-requirements";

test(AC_DICT_004.id, async () => {
  // C#'s InvalidOperationException is the error of ValueOrThrow on the failed build of the value.
  const caught = await rejected(() =>
    new NestedDictionaryBuilder<string, Item, ItemBuilder>(ItemBuilder)
      .withConfigured("a", (item) => item.invalid())
      .buildAsync(new VisitedObjects()),
  );
  expectThat(
    AC_DICT_004,
    caught instanceof Error &&
      caught.message === "Cannot get value from a failed result.",
  );
});
