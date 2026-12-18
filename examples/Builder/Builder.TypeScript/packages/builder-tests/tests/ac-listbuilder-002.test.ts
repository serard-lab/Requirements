import { test } from "vitest";
import {
  ListBuilder,
  ReferenceNotResolvedException,
  VisitedObjects,
} from "@rac-local/builder";
import { Item, ItemBuilder, expectThat, rejected } from "./samples.ts";
import { AC_LISTBUILDER_002 } from "@rac-local/builder-requirements";

test(AC_LISTBUILDER_002.id, async () => {
  const make = () => new ListBuilder<Item, ItemBuilder>(ItemBuilder);
  const shared = new ItemBuilder().withName("shared");
  const built = await make()
    .addBuilder(shared)
    .addBuilder(shared)
    .buildAsync(new VisitedObjects());
  expectThat(
    AC_LISTBUILDER_002,
    built.length === 2 && built[0] === built[1] && shared.instantiations === 1,
  );
  const visited = new VisitedObjects();
  const pending = new ItemBuilder();
  visited.isVisited(pending, pending);
  const caught = await rejected(() =>
    make().addBuilder(pending).buildAsync(visited),
  );
  expectThat(
    AC_LISTBUILDER_002,
    caught instanceof ReferenceNotResolvedException,
  );
});
