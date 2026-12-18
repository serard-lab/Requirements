import { test } from "vitest";
import { Reference, ReferenceList } from "@rac-local/builder";
import { Item, expectThat, thrown } from "./samples.ts";
import { AC_REFLIST_002 } from "@rac-local/builder-requirements";

test(AC_REFLIST_002.id, async () => {
  const [ab, unresolvedSibling, abc] = [
    new Item("ab"),
    new Item("ab"),
    new Item("abc"),
  ];
  const unresolved = Reference.unresolved<Item>();
  const first = Reference.resolvedTo(ab);
  const list = ReferenceList.withReferences([
    first,
    unresolved,
    Reference.resolvedTo(abc),
  ]);
  expectThat(
    AC_REFLIST_002,
    list.any() &&
      list.anyMatching((item) => item.name === "abc") &&
      !list.anyMatching((item) => item.name === "x"),
  );
  expectThat(
    AC_REFLIST_002,
    !new ReferenceList<Item>().any() &&
      !ReferenceList.withReferences([unresolved]).any(),
  );
  // all is false as soon as one reference is unresolved, and true for an empty list.
  expectThat(
    AC_REFLIST_002,
    !list.all((item) => item.name.length >= 2) &&
      new ReferenceList<Item>().all(() => false),
  );
  expectThat(
    AC_REFLIST_002,
    ReferenceList.withReferences([first, Reference.resolvedTo(abc)]).all(
      (item) => item.name.length >= 2,
    ),
  );
  const where = [...list.where((item) => item.name.length > 2)];
  expectThat(
    AC_REFLIST_002,
    where.length === 1 &&
      where[0] === abc &&
      [...list.select((item) => item.name.length)].join() === "2,3",
  );
  // Items are found by identity: an equal item is another item.
  expectThat(
    AC_REFLIST_002,
    list.contains(ab) && !list.contains(unresolvedSibling),
  );
  expectThat(
    AC_REFLIST_002,
    list.containsReference(first) &&
      !list.containsReference(Reference.resolvedTo(ab)),
  );
  // An index counts the unresolved references too.
  expectThat(AC_REFLIST_002, list.indexOf(abc) === 2);
  const missing = thrown(() => list.indexOf(unresolvedSibling));
  expectThat(
    AC_REFLIST_002,
    missing instanceof Error && missing.message === "Item not found",
  );
});
