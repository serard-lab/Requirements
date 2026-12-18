export class Node {
  readonly value: number;
  readonly next: Node | undefined;

  constructor(value: number, next: Node | undefined) {
    this.value = value;
    this.next = next;
  }
}
