import express from "express";
import { rateLimit } from "express-rate-limit";

const MAX_MESSAGE_LENGTH = 4000;
const HISTORY_LIMIT = 20;

class HttpError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

function getBearerToken(header) {
  const match = /^Bearer\s+(.+)$/i.exec(header ?? "");
  return match?.[1];
}

async function authenticate(token, apiBaseUrl, fetchImpl) {
  let response;
  try {
    response = await fetchImpl(`${apiBaseUrl}/api/auth/me`, {
      headers: { Authorization: `Bearer ${token}` },
      signal: AbortSignal.timeout(5000),
    });
  } catch {
    throw new HttpError(503, "Authentication service is unavailable.");
  }

  if ([401, 403, 404].includes(response.status)) {
    throw new HttpError(401, "A valid bearer token is required.");
  }
  if (!response.ok) {
    throw new HttpError(503, "Authentication service is unavailable.");
  }

  let user;
  try {
    user = await response.json();
  } catch {
    throw new HttpError(502, "Authentication service returned an invalid response.");
  }

  const userId = Number(user?.id ?? user?.Id);
  const role = user?.role ?? user?.Role;
  if (!Number.isSafeInteger(userId) || userId < 1 || typeof role !== "string") {
    throw new HttpError(502, "Authentication service returned an invalid user.");
  }
  return { userId, role };
}

async function getCurrentCart(token, apiBaseUrl, fetchImpl) {
  let response;
  try {
    response = await fetchImpl(`${apiBaseUrl}/api/cart`, {
      headers: { Authorization: `Bearer ${token}` },
      signal: AbortSignal.timeout(5000),
    });
  } catch {
    throw new HttpError(503, "Cart service is unavailable.");
  }
  if (!response.ok) {
    throw new HttpError(503, "Could not load the current cart.");
  }
  try {
    return await response.json();
  } catch {
    throw new HttpError(502, "Cart service returned an invalid response.");
  }
}

function redactSensitiveText(value) {
  return value
    .replace(/\b(?:cvv|cvc|security code)\s*[:#-]?\s*\d{3,4}\b/gi, "[REDACTED SECURITY CODE]")
    .replace(/\b(?:otp|one[-\s]?time password|verification code)\s*[:#-]?\s*\d{4,8}\b/gi, "[REDACTED ONE-TIME CODE]")
    .replace(/\b(?:\d[ -]?){13,19}\b/g, "[REDACTED CARD NUMBER]");
}

export function createChatApp({
  pool,
  runAgent,
  apiBaseUrl,
  fetchImpl = fetch,
  logger = console,
  policies = {},
}) {
  if (!pool || typeof pool.connect !== "function") {
    throw new TypeError("A PostgreSQL pool is required.");
  }
  if (typeof runAgent !== "function") {
    throw new TypeError("An agent function is required.");
  }
  if (!apiBaseUrl) {
    throw new TypeError("The ASP.NET API base URL is required.");
  }

  const app = express();
  app.use((request, response, next) => {
    const origin = request.get("origin");
    if (["http://localhost:5173", "http://127.0.0.1:5173"].includes(origin)) {
      response.set("Access-Control-Allow-Origin", origin);
    }
    response.set("Vary", "Origin");
    response.set("Access-Control-Allow-Headers", "Authorization, Content-Type");
    response.set("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
    if (request.method === "OPTIONS") return response.sendStatus(204);
    next();
  });
  app.use(express.json({ limit: "16kb" }));
  app.get("/health", (_request, response) => response.json({ status: "ok" }));
  app.get("/api/chat/history", async (request, response) => {
    try {
      const token = getBearerToken(request.get("authorization"));
      if (!token) {
        throw new HttpError(401, "A valid bearer token is required.");
      }

      const { userId } = await authenticate(token, apiBaseUrl, fetchImpl);
      const client = await pool.connect();
      try {
        const result = await client.query(
          `SELECT role, content
           FROM (
             SELECT id, role, content
             FROM chat_messages
             WHERE user_id = $1
             ORDER BY id DESC
             LIMIT $2
           ) recent
           ORDER BY id ASC`,
          [userId, HISTORY_LIMIT],
        );
        response.json(result.rows.map(({ role, content }) => ({
          role: role === "model" ? "assistant" : "user",
          content,
        })));
      } finally {
        client.release();
      }
    } catch (error) {
      if (error instanceof HttpError) {
        response.status(error.status).json({ error: error.message });
        return;
      }
      logger.error("Chat history could not be loaded:", error?.message ?? error);
      response.status(503).json({ error: "Chat history is temporarily unavailable." });
    }
  });
  app.post(
    "/api/chat",
    rateLimit({
      windowMs: 60_000,
      limit: 20,
      standardHeaders: true,
      legacyHeaders: false,
    }),
    async (request, response) => {
      try {
        const token = getBearerToken(request.get("authorization"));
        if (!token) {
          throw new HttpError(401, "A valid bearer token is required.");
        }

        const message =
          typeof request.body?.message === "string"
            ? request.body.message.trim()
            : "";
        if (!message || message.length > MAX_MESSAGE_LENGTH) {
          throw new HttpError(
            400,
            `Message must contain between 1 and ${MAX_MESSAGE_LENGTH} characters.`,
          );
        }

        const { userId, role } = await authenticate(token, apiBaseUrl, fetchImpl);
        const client = await pool.connect();
        try {
          const previousMessages = await client.query(
            `SELECT role, content
             FROM (
               SELECT id, role, content
               FROM chat_messages
               WHERE user_id = $1
               ORDER BY id DESC
               LIMIT $2
             ) recent
             ORDER BY id ASC`,
            [userId, HISTORY_LIMIT],
          );
          const history = previousMessages.rows.map(({ role, content }) => ({
            role,
            text: content,
          }));
          history.push({ role: "user", text: message });

          let reply;
          try {
            reply = await runAgent(history, {
              userToken: token,
              userId,
              userRole: role,
              policies,
              createSupportTicket: async ({ subject, message }) => {
                const ticketClient = await pool.connect();
                let transactionStarted = false;
                try {
                  await ticketClient.query("BEGIN");
                  transactionStarted = true;
                  const result = await ticketClient.query(
                    `INSERT INTO support_tickets (user_id, subject, message)
                     VALUES ($1, $2, $3)
                     RETURNING id`,
                    [
                      userId,
                      redactSensitiveText(subject),
                      redactSensitiveText(message),
                    ],
                  );
                  const ticketId = result.rows[0]?.id;
                  if (ticketId === undefined) {
                    throw new Error("Support ticket insert returned no ID.");
                  }
                  await ticketClient.query("COMMIT");
                  transactionStarted = false;
                  logger.info?.(`Support ticket ${ticketId} created.`);
                  return { ticketId: String(ticketId), status: "open" };
                } catch (error) {
                  if (transactionStarted) {
                    try {
                      await ticketClient.query("ROLLBACK");
                    } catch (rollbackError) {
                      logger.error(
                        "Support ticket rollback failed:",
                        rollbackError?.message ?? rollbackError,
                      );
                    }
                  }
                  logger.error("Support ticket could not be saved:", error?.message ?? error);
                  throw error;
                } finally {
                  ticketClient.release();
                }
              },
            });
          } catch (error) {
            logger.error("Chat agent request failed:", error?.message ?? error);
            throw new HttpError(502, "The assistant could not answer right now.");
          }
          if (typeof reply !== "string" || !reply.trim()) {
            throw new HttpError(502, "The assistant returned an invalid response.");
          }

          const cart =
            role.toLowerCase() === "customer"
              ? await getCurrentCart(token, apiBaseUrl, fetchImpl)
              : null;

          await client.query("BEGIN");
          try {
            await client.query(
              `INSERT INTO chat_messages (user_id, role, content)
               VALUES ($1, 'user', $2), ($1, 'model', $3)`,
              [userId, message, reply.trim()],
            );
            await client.query("COMMIT");
          } catch (error) {
            try {
              await client.query("ROLLBACK");
            } catch (rollbackError) {
              logger.error(
                "Chat history rollback failed:",
                rollbackError?.message ?? rollbackError,
              );
            }
            logger.error("Chat history could not be saved:", error?.message ?? error);
            throw new HttpError(503, "Chat history is temporarily unavailable.");
          }

          response.json({ reply: reply.trim(), cart });
        } finally {
          client.release();
        }
      } catch (error) {
        if (error instanceof HttpError) {
          response.status(error.status).json({ error: error.message });
          return;
        }
        logger.error("Chat request failed:", error?.message ?? error);
        response.status(503).json({ error: "Chat service is temporarily unavailable." });
      }
    },
  );
  app.use((error, _request, response, _next) => {
    if (error?.type === "entity.parse.failed") {
      response.status(400).json({ error: "Request body must be valid JSON." });
      return;
    }
    if (error?.type === "entity.too.large") {
      response.status(413).json({ error: "Request body is too large." });
      return;
    }
    logger.error("Chat request parsing failed:", error?.message ?? error);
    response.status(400).json({ error: "Request could not be processed." });
  });

  return app;
}
