export const Color = {
  Red: "Red",
  Green: "Green",
} as const;

export type Color = (typeof Color)[keyof typeof Color];
