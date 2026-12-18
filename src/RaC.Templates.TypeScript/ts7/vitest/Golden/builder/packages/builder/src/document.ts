export class Document {
  readonly title: string;
  readonly sections: readonly string[];

  constructor(title: string, sections: readonly string[]) {
    this.title = title;
    this.sections = sections;
  }
}
