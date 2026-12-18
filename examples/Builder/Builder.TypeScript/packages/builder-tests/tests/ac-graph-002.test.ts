import { test } from "vitest";
import { TeamBuilder, expectThat } from "./samples.ts";
import { AC_GRAPH_002 } from "@rac-local/builder-requirements";

test(AC_GRAPH_002.id, async () => {
  const built = await new TeamBuilder("Core", "Ada", "Grace").buildAsync();
  const team = built.valueOrThrow().resolved();
  expectThat(
    AC_GRAPH_002,
    team.name === "Core" &&
      team.members.map((member) => member.name).join() === "Ada,Grace",
  );
  expectThat(
    AC_GRAPH_002,
    team.members.every((member) => member.team === team),
  );
});
