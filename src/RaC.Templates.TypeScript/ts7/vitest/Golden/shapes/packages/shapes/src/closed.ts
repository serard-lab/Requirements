export class Closed {
  readonly at: bigint;
  readonly reason: string | undefined;

  constructor(at: bigint, reason: string | undefined) {
    this.at = at;
    this.reason = reason;
  }
}
