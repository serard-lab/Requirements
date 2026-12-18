import { test } from "vitest";
import { DictionaryBuilder } from "@rac-local/builder";
import { expectThat } from "./samples.ts";
import { AC_DICT_001 } from "@rac-local/builder-requirements";

test(AC_DICT_001.id, async () => {
  expectThat(
    AC_DICT_001,
    new DictionaryBuilder<string, number>().build().size === 0,
  );
  const builder = new DictionaryBuilder<string, number>();
  expectThat(
    AC_DICT_001,
    builder.with_("a", 1).with_("b", 2).with_("a", 3) === builder,
  );
  const built = builder.build();
  expectThat(
    AC_DICT_001,
    built.size === 2 && built.get("a") === 3 && built.get("b") === 2,
  );
});
