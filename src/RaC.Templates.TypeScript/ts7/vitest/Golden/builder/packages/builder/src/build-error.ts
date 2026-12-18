export const BuildError = {
  MissingTitle: "MissingTitle",
} as const;

export type BuildError = (typeof BuildError)[keyof typeof BuildError];
