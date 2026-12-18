import type { Result } from "@rac-local/result";

import { BuildError } from "./build-error.ts";
import { Document } from "./document.ts";

export class DocumentBuilder {
  // The state goes here.

  get title(): string | undefined {
    throw new Error("Not yet implemented");
  }

  get sections(): readonly string[] {
    throw new Error("Not yet implemented");
  }

  /** BUILDER:OP-SET-TITLE */
  setTitle(title: string): this {
    void title;
    throw new Error("Not yet implemented: BUILDER:OP-SET-TITLE");
  }

  /** BUILDER:OP-ADD-SECTION */
  addSection(section: string): this {
    void section;
    throw new Error("Not yet implemented: BUILDER:OP-ADD-SECTION");
  }

  /** BUILDER:OP-BUILD */
  build(): Result<Document, BuildError> {
    throw new Error("Not yet implemented: BUILDER:OP-BUILD");
  }
}
