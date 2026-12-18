import { greet } from "@rac-local/sample-base";

/** Greets someone, loudly. */
export const welcome = (name: string): string => `${greet(name)}!`;
