// Admin master password.
//  - master.json keeps only the scrypt hash of the password (and salts), never the password itself;
//  - the saved UGS key is encrypted with a key derived from the password (AES-256-GCM) in .env.enc;
//  - without the password the key cannot be read, even with access to the files.
// Both files are in .gitignore.

import { scrypt, randomBytes, timingSafeEqual, createCipheriv, createDecipheriv } from "node:crypto";
import { readFileSync, writeFileSync, existsSync, unlinkSync, renameSync } from "node:fs";
import { join } from "node:path";
import { HERE, ENV_FILE, loadDotEnv } from "./ugs-api.mjs";

export const MASTER_FILE = join(HERE, "master.json");
export const VAULT_FILE = join(HERE, ".env.enc");

// scrypt N=2^15: ~0.1 s per attempt, so offline guessing is slow.
const KDF = { N: 1 << 15, r: 8, p: 1, maxmem: 64 * 1024 * 1024 };

function derive(password, salt) {
  return new Promise((resolve, reject) =>
    scrypt(Buffer.from(String(password).normalize("NFC"), "utf8"), salt, 32, KDF, (e, k) => (e ? reject(e) : resolve(k))));
}

export function hasMaster() {
  return existsSync(MASTER_FILE);
}

function readMaster() {
  const m = JSON.parse(readFileSync(MASTER_FILE, "utf8"));
  if (m.v !== 1 || m.kdf !== "scrypt") throw new Error("unknown master.json format");
  return m;
}

/**
 * Checks the password. Returns the vault key (for .env.enc) or null.
 * The hash and the vault key are derived with different salts: knowing the hash gives nothing for decryption.
 */
export async function unlock(password) {
  const m = readMaster();
  const hash = await derive(password, Buffer.from(m.salt, "base64"));
  const expected = Buffer.from(m.hash, "base64");
  if (hash.length !== expected.length || !timingSafeEqual(hash, expected)) return null;
  return derive(password, Buffer.from(m.vaultSalt, "base64"));
}

/**
 * Sets (or changes) the password. If there are saved keys, they are re-encrypted with the new one:
 * pass oldVaultKey (from unlock with the old password).
 */
export async function setMaster(newPassword, oldVaultKey = null) {
  if (String(newPassword).length < 12) throw new Error("the password must be at least 12 characters");
  const creds = oldVaultKey && existsSync(VAULT_FILE) ? readVault(oldVaultKey) : null;
  if (existsSync(VAULT_FILE) && !creds) throw new Error("there is an encrypted key: changing the password needs the old one");

  const salt = randomBytes(16);
  const vaultSalt = randomBytes(16);
  const m = {
    v: 1, kdf: "scrypt", N: KDF.N, r: KDF.r, p: KDF.p,
    salt: salt.toString("base64"),
    hash: (await derive(newPassword, salt)).toString("base64"),
    vaultSalt: vaultSalt.toString("base64"),
  };
  const newKey = await derive(newPassword, vaultSalt);
  if (creds) writeVault(newKey, creds, true);
  atomicWrite(MASTER_FILE, JSON.stringify(m, null, 2) + "\n");
  return newKey;
}

// ------------------------------------------------------------------ encrypted UGS key

export function hasVault() {
  return existsSync(VAULT_FILE);
}

export function readVault(key) {
  if (!existsSync(VAULT_FILE)) return null;
  const box = JSON.parse(readFileSync(VAULT_FILE, "utf8"));
  const d = createDecipheriv("aes-256-gcm", key, Buffer.from(box.iv, "base64"));
  d.setAuthTag(Buffer.from(box.tag, "base64"));
  const plain = Buffer.concat([d.update(Buffer.from(box.data, "base64")), d.final()]);
  return JSON.parse(plain.toString("utf8"));
}

export function writeVault(key, creds, atomic = false) {
  const iv = randomBytes(12);
  const c = createCipheriv("aes-256-gcm", key, iv);
  const data = Buffer.concat([c.update(JSON.stringify(creds), "utf8"), c.final()]);
  const box = { v: 1, iv: iv.toString("base64"), tag: c.getAuthTag().toString("base64"), data: data.toString("base64") };
  const text = JSON.stringify(box) + "\n";
  if (atomic) atomicWrite(VAULT_FILE, text); else writeFileSync(VAULT_FILE, text, { mode: 0o600 });
}

export function deleteVault() {
  if (existsSync(VAULT_FILE)) unlinkSync(VAULT_FILE);
}

/** An old plaintext .env → into the encrypted store, and the plaintext file is deleted. */
export function migratePlainEnv(key) {
  if (!existsSync(ENV_FILE)) return false;
  const env = loadDotEnv(ENV_FILE);
  if (env.UGS_KEY_ID && env.UGS_SECRET_KEY) {
    writeVault(key, { keyId: env.UGS_KEY_ID, secret: env.UGS_SECRET_KEY, projectId: env.UGS_PROJECT_ID, envId: env.UGS_ENV_ID });
  }
  unlinkSync(ENV_FILE);
  return true;
}

function atomicWrite(file, text) {
  const tmp = file + ".tmp";
  writeFileSync(tmp, text, { mode: 0o600 });
  renameSync(tmp, file);
}
