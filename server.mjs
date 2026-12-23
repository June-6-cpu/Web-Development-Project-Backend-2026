import "dotenv/config";
import { Pool } from "pg";
import { runAgent } from "./agent.mjs";
import { createChatApp } from "./chatServer.mjs";

const databaseUrl = process.env.DATABASE_URL;
if (!databaseUrl) {
  throw new Error("DATABASE_URL is required.");
}

const pool = new Pool({ connectionString: databaseUrl });
pool.on("error", (error) => {
  console.error("Unexpected PostgreSQL pool error:", error.message);
});

const app = createChatApp({
  pool,
  runAgent,
  apiBaseUrl: (process.env.API_BASE_URL || "http://localhost:5151").replace(/\/+$/, ""),
  policies: {
    shipping: process.env.SHIPPING_POLICY || "",
    returns: process.env.RETURN_POLICY || "",
    payment: process.env.PAYMENT_POLICY || "",
  },
});

const port = Number(process.env.PORT || 3002);
const server = app.listen(port, () => {
  console.log(`Chat service listening on port ${port}.`);
});

async function shutdown() {
  server.close(async (error) => {
    await pool.end();
    if (error) {
      console.error("Chat service shutdown failed:", error.message);
      process.exitCode = 1;
    }
  });
}

process.once("SIGINT", shutdown);
process.once("SIGTERM", shutdown);
