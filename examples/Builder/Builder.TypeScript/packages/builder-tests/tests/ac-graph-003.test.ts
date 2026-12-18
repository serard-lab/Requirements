import { test } from "vitest";
import { MemberName, VisitedObjects } from "@rac-local/builder";
import { Item, ProbeBuilder, expectThat } from "./samples.ts";
import { AC_GRAPH_003 } from "@rac-local/builder-requirements";

test(AC_GRAPH_003.id, async () => {
  const visited = new VisitedObjects();
  const builder = new ProbeBuilder();
  expectThat(
    AC_GRAPH_003,
    !visited.isVisited(undefined, builder) && !visited.isVisited(null, builder),
  );
  const first = new MemberName("name", Item);
  const equal = new MemberName("name", Item);
  expectThat(AC_GRAPH_003, first.equals(equal));
  expectThat(
    AC_GRAPH_003,
    !visited.isVisited(first, builder) && visited.isVisited(first, builder),
  );
  expectThat(
    AC_GRAPH_003,
    !visited.isVisited(equal, builder) && visited.isVisited(equal, builder),
  );
});
