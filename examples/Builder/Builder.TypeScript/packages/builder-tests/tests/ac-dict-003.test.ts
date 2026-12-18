import { test } from "vitest";
import {
  NestedDictionaryBuilder,
  ReferenceNotResolvedException,
  VisitedObjects,
} from "@rac-local/builder";
import { Item, ItemBuilder, expectThat, rejected } from "./samples.ts";
import { AC_DICT_003 } from "@rac-local/builder-requirements";

test(AC_DICT_003.id, async () => {
  const make = () =>
    new NestedDictionaryBuilder<string, Item, ItemBuilder>(ItemBuilder);
  const shared = new ItemBuilder().withName("shared");
  const built = await make()
    .withBuilder("a", shared)
    .withBuilder("b", shared)
    .buildAsync(new VisitedObjects());
  expectThat(
    AC_DICT_003,
    built.get("a") === built.get("b") && shared.instantiations === 1,
  );
  // The value builders see the visited objects of the parent: one that the parent visited is not built again.
  const visited = new VisitedObjects();
  const pending = new ItemBuilder();
  visited.isVisited(pending, pending);
  const caught = await rejected(() =>
    make().withBuilder("a", pending).buildAsync(visited),
  );
  expectThat(AC_DICT_003, caught instanceof ReferenceNotResolvedException);
});
