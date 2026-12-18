import { test } from "vitest";
import { Reference, ReferenceList } from "@rac-local/builder";
import { Item, expectThat } from "./samples.ts";
import { AC_REFLIST_003 } from "@rac-local/builder-requirements";

test(AC_REFLIST_003.id, async () => {
  const [a, b, c, d] = [
    new Item("a"),
    new Item("b"),
    new Item("c"),
    new Item("d"),
  ];
  const list = new ReferenceList<Item>();
  list.addReference(Reference.resolvedTo(a));
  list.add(b);
  list.insert(0, c);
  const sequence = () => [...list.asEnumerable()];
  expectThat(
    AC_REFLIST_003,
    sequence().join() === [c, a, b].join() &&
      sequence().every((item, index) => item === [c, a, b][index]),
  );
  list.setItem(1, d);
  expectThat(
    AC_REFLIST_003,
    sequence().every((item, index) => item === [c, d, b][index]) &&
      list.count === 3,
  );
  list.removeAt(0);
  expectThat(
    AC_REFLIST_003,
    list.remove(b) &&
      !list.remove(a) &&
      list.count === 1 &&
      sequence()[0] === d,
  );
  list.clear();
  expectThat(AC_REFLIST_003, list.count === 0);
});
