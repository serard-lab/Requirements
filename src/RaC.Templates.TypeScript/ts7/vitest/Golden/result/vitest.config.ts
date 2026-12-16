import { defineConfig } from "vitest/config";

export default defineConfig({
  test: {
    include: ["packages/*/tests/**/*.test.ts"],
    reporters: ["default", "junit"],
    outputFile: { junit: ".rac/test-results/typescript/junit.xml" },
  },
});
