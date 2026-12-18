/** What a value needs to be compared by its content rather than its identity. */
interface Comparable {
  equals(other: unknown): boolean;
}

const comparable = (value: unknown): value is Comparable =>
  typeof value === "object" &&
  value !== null &&
  typeof (value as Partial<Comparable>).equals === "function";

/**
 * Whether two values are equal, as C#'s EqualityComparer.Default: by their
 * equals method when they have one, otherwise as Object.is compares them.
 */
export const same = (left: unknown, right: unknown): boolean =>
  Object.is(left, right) || (comparable(left) && left.equals(right));

/**
 * A hash of a value that agrees with same for numbers, text and other
 * primitives, and gives one hash for every object, which keeps it consistent
 * with any equals method.
 */
export const hash = (value: unknown): number => {
  const text =
    typeof value === "object" && value !== null
      ? "object"
      : `${typeof value}:${String(value)}`;
  let result = 17;
  for (let index = 0; index < text.length; index++) {
    result = (Math.imul(result, 31) + text.charCodeAt(index)) | 0;
  }
  return result;
};
