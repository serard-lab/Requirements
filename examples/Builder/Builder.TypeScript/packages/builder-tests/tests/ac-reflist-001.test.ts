import { test } from "vitest";
import {
  Reference,
  ReferenceList,
  ReferenceNotResolvedException,
} from "@rac-local/builder";
import { Item, expectThat, thrown } from "./samples.ts";
import { AC_REFLIST_001 } from "@rac-local/builder-requirements";

test(AC_REFLIST_001.id, async () => {
  // A reference list holds objects, as C#'s class constraint says: items stand for the specification's strings.
  const [a, b] = [new Item("a"), new Item("b")];
  const list = ReferenceList.withReferences([
    Reference.resolvedTo(a),
    Reference.unresolved<Item>(),
    Reference.resolvedTo(b),
  ]);
  expectThat(AC_REFLIST_001, list.count === 3 && !list.isReadOnly);
  const sequence = (items: Iterable<Item | undefined>) =>
    [...items].map((item) => item?.name ?? "-").join();
  expectThat(
    AC_REFLIST_001,
    sequence(list.asEnumerable()) === "a,b" &&
      sequence(list.queryable) === "a,b",
  );
  const enumerated: Item[] = [];
  for (const item of list) enumerated.push(item);
  expectThat(AC_REFLIST_001, sequence(enumerated) === "a,b");
  const copy = new Array<Item>(4);
  list.copyTo(copy, 1);
  expectThat(
    AC_REFLIST_001,
    copy.length === 4 &&
      copy[0] === undefined &&
      copy[1] === a &&
      copy[2] === b &&
      copy[3] === undefined,
  );
  expectThat(AC_REFLIST_001, list.elementAt(0) === a && list.item(2) === b);
  expectThat(
    AC_REFLIST_001,
    thrown(() => list.elementAt(1)) instanceof ReferenceNotResolvedException,
  );
  expectThat(
    AC_REFLIST_001,
    thrown(() => list.item(1)) instanceof ReferenceNotResolvedException,
  );
  expectThat(
    AC_REFLIST_001,
    [...new ReferenceList<Item>().asEnumerable()].length === 0,
  );
});
