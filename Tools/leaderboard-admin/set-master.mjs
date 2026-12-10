#!/usr/bin/env node
// Set or change the admin master password:  node set-master.mjs
// The password is typed hidden. Only its hash goes to master.json.
// If a password is already set, the old one is asked first (the saved UGS key is re-encrypted).

import { hasMaster, unlock, setMaster } from "./master.mjs";
import { lines } from "./prompt.mjs";

async function main() {
  const input = await lines();
  let oldKey = null;
  if (hasMaster()) {
    const old = await input.ask("Current master password: ");
    oldKey = await unlock(old);
    if (!oldKey) throw new Error("wrong password");
  }
  const pw = await input.ask("New master password: ");
  const again = await input.ask("Repeat: ");
  if (pw !== again) throw new Error("the passwords do not match");
  await setMaster(pw, oldKey);
  input.close();
  console.log("Done. master.json saved (only the hash).");
}

main().catch((e) => { console.error("Error:", e.message); process.exit(1); });
