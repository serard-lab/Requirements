import { expect, test } from "vitest";
import { welcome } from "../src/index.ts";

test("uses the published package", () => {
  expect(welcome("RaC")).toBe("Hello, RaC!");
});
