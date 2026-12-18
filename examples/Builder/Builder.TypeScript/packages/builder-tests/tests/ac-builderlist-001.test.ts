import { test } from "vitest";
import { BuilderList } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat } from "./samples.ts";
import { AC_BUILDERLIST_001 } from "@rac-local/builder-requirements";

test(AC_BUILDERLIST_001.id, async () => {
  const list = new BuilderList<Item, ItemBuilder>(ItemBuilder);
  expectThat(
    AC_BUILDERLIST_001,
    list
      .new_((builder) => builder.withName("first"))
      .new_((builder) => builder.withName("second")) === list,
  );
  expectThat(AC_BUILDERLIST_001, list.length === 2);
  const built: string[] = [];
  for (const builder of list)
    built.push((await builder.buildAsync()).valueOrThrow().resolved().name);
  expectThat(AC_BUILDERLIST_001, built.join() === "first,second");
});
