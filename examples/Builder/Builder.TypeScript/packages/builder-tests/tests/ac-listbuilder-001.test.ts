import { test } from "vitest";
import { ListBuilder, VisitedObjects } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat } from "./samples.ts";
import { AC_LISTBUILDER_001 } from "@rac-local/builder-requirements";

test(AC_LISTBUILDER_001.id, async () => {
  const [a, b] = [new Item("a"), new Item("b")];
  const builder = new ListBuilder<Item, ItemBuilder>(ItemBuilder);
  expectThat(
    AC_LISTBUILDER_001,
    builder.addConfigured((item) => item.withName("c")) === builder,
  );
  expectThat(AC_LISTBUILDER_001, builder.add(a) === builder);
  expectThat(
    AC_LISTBUILDER_001,
    builder.addBuilder(new ItemBuilder().withName("d")) === builder,
  );
  builder.add(b);
  const built = await builder.buildAsync(new VisitedObjects());
  expectThat(
    AC_LISTBUILDER_001,
    built.map((item) => item.name).join() === "a,b,c,d",
  );
  expectThat(AC_LISTBUILDER_001, built[0] === a && built[1] === b);
  expectThat(
    AC_LISTBUILDER_001,
    (
      await new ListBuilder<Item, ItemBuilder>(ItemBuilder).buildAsync(
        new VisitedObjects(),
      )
    ).length === 0,
  );
});
