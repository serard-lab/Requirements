export class ValidationError {
  readonly errorMessage: string | undefined;
  readonly memberNames: Iterable<string>;

  constructor(errorMessage: string | undefined, memberNames: Iterable<string>) {
    this.errorMessage = errorMessage;
    this.memberNames = memberNames;
  }
}
