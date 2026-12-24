export interface ToolsPolicy {
  readonly template: string;
  readonly variables: Readonly<Record<string, string>>;
}
