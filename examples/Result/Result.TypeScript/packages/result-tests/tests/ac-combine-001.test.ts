import { test } from "vitest";
import { Result, ValidatedResult } from "@rac-local/result";
import { AC_COMBINE_001 } from "@rac-local/result-requirements";
import { expectThat } from "./samples.ts";

test(AC_COMBINE_001.id, async () => {
  const s = (value: number) => ValidatedResult.success(value);
  const pair = Result.combine2(s(1), ValidatedResult.success("two"));
  expectThat(AC_COMBINE_001, pair.isSuccess && pair.value?.join() === "1,two");
  expectThat(
    AC_COMBINE_001,
    Result.combine3(s(1), s(2), s(3)).value?.join() === "1,2,3",
  );
  expectThat(
    AC_COMBINE_001,
    Result.combine4(s(1), s(2), s(3), s(4)).value?.join() === "1,2,3,4",
  );
  expectThat(
    AC_COMBINE_001,
    Result.combine5(s(1), s(2), s(3), s(4), s(5)).value?.join() === "1,2,3,4,5",
  );
  expectThat(
    AC_COMBINE_001,
    Result.combine6(s(1), s(2), s(3), s(4), s(5), s(6)).value?.join() ===
      "1,2,3,4,5,6",
  );
  expectThat(
    AC_COMBINE_001,
    Result.combine7(s(1), s(2), s(3), s(4), s(5), s(6), s(7)).value?.join() ===
      "1,2,3,4,5,6,7",
  );
});
