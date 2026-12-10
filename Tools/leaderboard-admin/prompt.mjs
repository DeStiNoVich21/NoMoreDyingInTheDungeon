// Password input for the command-line tools.

// Reads lines from stdin: hidden when typing in a console, plain lines when piped.
export async function lines() {
  const stdin = process.stdin;
  if (!stdin.isTTY) {
    const chunks = [];
    for await (const c of stdin) chunks.push(c);
    const queue = Buffer.concat(chunks).toString("utf8").split(/\r?\n/);
    return { ask: async () => queue.shift() ?? "", close() {} };
  }
  return {
    ask(prompt) {
      return new Promise((resolve) => {
        process.stdout.write(prompt);
        stdin.setRawMode(true);
        stdin.resume();
        let s = "";
        const onData = (buf) => {
          for (const ch of buf.toString("utf8")) {
            if (ch === "\r" || ch === "\n") {
              stdin.setRawMode(false); stdin.pause(); stdin.off("data", onData);
              process.stdout.write("\n");
              return resolve(s);
            }
            if (ch === "\u0003") { process.stdout.write("\n"); process.exit(130); }
            if (ch === "\u007f" || ch === "\b") s = s.slice(0, -1);
            else s += ch;
          }
        };
        stdin.on("data", onData);
      });
    },
    close() {},
  };
}
