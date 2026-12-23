import "dotenv/config";
import { readdir, readFile } from "node:fs/promises";
import { fileURLToPath } from "node:url";
import { Pool } from "pg";

const databaseUrl = process.env.DATABASE_URL;
if (!databaseUrl) {
  throw new Error("DATABASE_URL is required.");
}

const migrationsUrl = new URL("./migrations/", import.meta.url);
const migrationsPath = fileURLToPath(migrationsUrl);
const migrations = (await readdir(migrationsPath))
  .filter((name) => /^\d+_[\w-]+\.sql$/.test(name))
  .sort();
if (migrations.length === 0) {
  throw new Error("No SQL migrations were found.");
}

const pool = new Pool({ connectionString: databaseUrl });

try {
  for (const migrationName of migrations) {
    const migration = await readFile(new URL(migrationName, migrationsUrl), "utf8");
    await pool.query(migration);
    console.log(`Applied ${migrationName}.`);
  }
} finally {
  await pool.end();
}
