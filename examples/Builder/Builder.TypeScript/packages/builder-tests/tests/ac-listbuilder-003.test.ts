import { test } from "vitest";
import { ListBuilder, VisitedObjects } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat, rejected } from "./samples.ts";
import { AC_LISTBUILDER_003 } from "@rac-local/builder-requirements";

test(AC_LISTBUILDER_003.id, async () => {
  // C#'s InvalidOperationException is the error of ValueOrThrow on the failed build of the item.
  const caught = await rejected(() =>
    new ListBuilder<Item, ItemBuilder>(ItemBuilder)
      .addConfigured((item) => item.invalid())
      .buildAsync(new VisitedObjects()),
  );
  expectThat(
    AC_LISTBUILDER_003,
    caught instanceof Error &&
      caught.message === "Cannot get value from a failed result.",
  );
});
