import { test } from "vitest";
import { NestedDictionaryBuilder, VisitedObjects } from "@rac-local/builder";
import { Item, ItemBuilder, expectThat } from "./samples.ts";
import { AC_DICT_002 } from "@rac-local/builder-requirements";

test(AC_DICT_002.id, async () => {
  const direct = new Item("direct");
  const make = () =>
    new NestedDictionaryBuilder<string, Item, ItemBuilder>(ItemBuilder);
  const builder = make();
  expectThat(AC_DICT_002, builder.with_("value", direct) === builder);
  expectThat(
    AC_DICT_002,
    builder.withConfigured("configured", (item) =>
      item.withName("configured"),
    ) === builder,
  );
  expectThat(
    AC_DICT_002,
    builder.withBuilder("builder", new ItemBuilder().withName("builder")) ===
      builder,
  );
  const built = await builder.buildAsync(new VisitedObjects());
  expectThat(AC_DICT_002, built.size === 3 && built.get("value") === direct);
  expectThat(
    AC_DICT_002,
    built.get("configured")?.name === "configured" &&
      built.get("builder")?.name === "builder",
  );
  expectThat(
    AC_DICT_002,
    (await make().buildAsync(new VisitedObjects())).size === 0,
  );

  // The last entry of a key wins, whatever its kind.
  const overridden = await make()
    .withConfigured("a", (item) => item.withName("built"))
    .with_("a", direct)
    .with_("b", direct)
    .withConfigured("b", (item) => item.withName("built"))
    .with_("c", direct)
    .withBuilder("c", new ItemBuilder().withName("builder"))
    .buildAsync(new VisitedObjects());
  expectThat(
    AC_DICT_002,
    overridden.get("a") === direct &&
      overridden.get("b")?.name === "built" &&
      overridden.get("c")?.name === "builder",
  );
});
