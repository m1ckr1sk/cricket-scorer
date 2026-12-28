/** The API and database do not accept longer names. */
export const maxNameLength = 100;

/** Reads one name per line, ignoring blank lines, list numbers and bullets such as "1." or "-". */
export function parseNames(text: string): string[] {
  return text
    .split(/\r?\n/)
    .map((line) => line.replace(/^\s*(?:\d{1,2}[.)]|[-•*])\s+/, '').replace(/\s+/g, ' ').trim())
    .filter((name) => name.length > 0);
}

const toKey = (name: string) => name.trim().toLowerCase();

export function isNameTaken(name: string, existing: { name: string }[]): boolean {
  return existing.some((item) => toKey(item.name) === toKey(name));
}

/** Splits names into those to add and those already there, or repeated in the list. */
export function splitNewNames(names: string[], existing: { name: string }[]) {
  const seen = new Set(existing.map((item) => toKey(item.name)));
  const added: string[] = [];
  const skipped: string[] = [];

  for (const name of names) {
    if (seen.has(toKey(name))) {
      skipped.push(name);
    } else {
      seen.add(toKey(name));
      added.push(name);
    }
  }

  return { added, skipped };
}

export function countOf(count: number, noun: string): string {
  return `${count} ${noun}${count === 1 ? '' : 's'}`;
}
