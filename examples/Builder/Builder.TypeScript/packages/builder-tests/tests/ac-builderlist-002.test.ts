import { test } from "vitest";
import { BuilderList } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat } from "./samples.ts";
import { AC_BUILDERLIST_002 } from "@rac-local/builder-requirements";

test(AC_BUILDERLIST_002.id, async () => {
  const list = new BuilderList<Item, ItemBuilder>(ItemBuilder)
    .new_((builder) => builder.withName("a"))
    .new_((builder) => builder.withName("b"));
  const references = list.asReferenceList();
  expectThat(AC_BUILDERLIST_002, references.count === 2 && !references.any());
  expectThat(
    AC_BUILDERLIST_002,
    list.every((builder) => references.containsReference(builder.reference())),
  );
  for (const builder of list) await builder.buildAsync();
  expectThat(
    AC_BUILDERLIST_002,
    [...references.select((item) => item.name)].join() === "a,b",
  );
});
