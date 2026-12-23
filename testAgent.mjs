import assert from "node:assert/strict";
import { afterEach, test } from "node:test";
import { createChatApp } from "./chatServer.mjs";
import { runAgent } from "./agent.mjs";

const servers = [];

function createPool() {
  const messages = [];
  const tickets = [];
  async function query(sql, values = []) {
    if (sql.includes("INSERT INTO support_tickets")) {
      const ticket = {
        id: String(tickets.length + 1),
        userId: values[0],
        subject: values[1],
        message: values[2],
      };
      tickets.push(ticket);
      return { rows: [{ id: ticket.id }] };
    }
    if (sql === "BEGIN" || sql === "COMMIT" || sql === "ROLLBACK") {
      return { rows: [] };
    }
    if (sql.includes("SELECT role, content")) {
      const userId = values[0];
      const limit = values[1];
      return {
        rows: messages
          .filter((message) => message.userId === userId)
          .slice(-limit)
          .map(({ role, content }) => ({ role, content })),
      };
    }
    if (sql.includes("INSERT INTO chat_messages")) {
      messages.push(
        { userId: values[0], role: "user", content: values[1] },
        { userId: values[0], role: "model", content: values[2] },
      );
      return { rows: [] };
    }
    throw new Error(`Unexpected SQL in test: ${sql}`);
  }

  return {
    messages,
    tickets,
    query,
    async connect() {
      return {
        query,
        release() {},
      };
    },
  };
}

async function startChatServer(options) {
  const app = createChatApp({
    pool: createPool(),
    runAgent: async () => "Test reply",
    apiBaseUrl: "http://aspnet.test",
    fetchImpl: async (url) => {
      if (url.endsWith("/api/auth/me")) {
        return Response.json({ id: 1, role: "RestaurantOwner" });
      }
      return Response.json({ message: "Unexpected API request." }, { status: 404 });
    },
    logger: { error() {} },
    ...options,
  });
  const server = app.listen(0);
  servers.push(server);
  await new Promise((resolve) => server.once("listening", resolve));
  return `http://127.0.0.1:${server.address().port}`;
}

afterEach(async () => {
  await Promise.all(
    servers.splice(0).map(
      (server) =>
        new Promise((resolve, reject) =>
          server.close((error) => (error ? reject(error) : resolve())),
        ),
    ),
  );
});

test("requires a bearer token before calling authentication or the agent", async () => {
  const baseUrl = await startChatServer({
    fetchImpl: async () => {
      throw new Error("Authentication should not be called.");
    },
    runAgent: async () => {
      throw new Error("The agent should not be called.");
    },
  });

  const response = await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ message: "Hello" }),
  });

  assert.equal(response.status, 401);
});

test("authenticates, stores both turns, and returns the chat response shape", async () => {
  const pool = createPool();
  const baseUrl = await startChatServer({
    pool,
    fetchImpl: async (url, options) => {
      assert.equal(url, "http://aspnet.test/api/auth/me");
      assert.equal(options.headers.Authorization, "Bearer valid-token");
      return Response.json({ id: 42, role: "RestaurantOwner" });
    },
    runAgent: async (history) => {
      assert.deepEqual(history, [{ role: "user", text: "Hello" }]);
      return "Welcome!";
    },
  });

  const response = await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers: {
      Authorization: "Bearer valid-token",
      "Content-Type": "application/json",
    },
    body: JSON.stringify({ message: "  Hello  " }),
  });

  assert.equal(response.status, 200);
  assert.deepEqual(await response.json(), { reply: "Welcome!", cart: null });
  assert.deepEqual(pool.messages, [
    { userId: 42, role: "user", content: "Hello" },
    { userId: 42, role: "model", content: "Welcome!" },
  ]);
});

test("requires authentication to read chat history", async () => {
  const baseUrl = await startChatServer({
    fetchImpl: async () => {
      throw new Error("Authentication should not be called.");
    },
  });
  const response = await fetch(`${baseUrl}/api/chat/history`);
  assert.equal(response.status, 401);
});

test("returns only the authenticated user's persisted chat history", async () => {
  const pool = createPool();
  const baseUrl = await startChatServer({
    pool,
    fetchImpl: async () => Response.json({ id: 42, role: "Customer" }),
    runAgent: async () => "AI reply",
  });
  const headers = {
    Authorization: "Bearer valid-token",
    "Content-Type": "application/json",
  };

  await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers,
    body: JSON.stringify({ message: "Hi assistant" }),
  });

  const response = await fetch(`${baseUrl}/api/chat/history`, {
    headers: { Authorization: "Bearer valid-token" },
  });
  assert.equal(response.status, 200);
  assert.deepEqual(await response.json(), [
    { role: "user", content: "Hi assistant" },
    { role: "assistant", content: "AI reply" },
  ]);
});

test("does not share chat history between authenticated users", async () => {
  const pool = createPool();
  const seenHistories = [];
  const baseUrl = await startChatServer({
    pool,
    fetchImpl: async (_url, options) =>
      Response.json({
        id: options.headers.Authorization.endsWith("one") ? 1 : 2,
        role: "RestaurantOwner",
      }),
    runAgent: async (history) => {
      seenHistories.push(history);
      return "Reply";
    },
  });

  for (const token of ["one", "two"]) {
    const response = await fetch(`${baseUrl}/api/chat`, {
      method: "POST",
      headers: {
        Authorization: `Bearer ${token}`,
        "Content-Type": "application/json",
      },
      body: JSON.stringify({ message: "Hello" }),
    });
    assert.equal(response.status, 200);
  }

  assert.deepEqual(seenHistories, [
    [{ role: "user", text: "Hello" }],
    [{ role: "user", text: "Hello" }],
  ]);
});

test("rejects expired or invalid bearer tokens", async () => {
  const baseUrl = await startChatServer({
    fetchImpl: async () => new Response(null, { status: 401 }),
  });

  const response = await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers: {
      Authorization: "Bearer expired-token",
      "Content-Type": "application/json",
    },
    body: JSON.stringify({ message: "Hello" }),
  });

  assert.equal(response.status, 401);
});

test("returns JSON for malformed request bodies", async () => {
  const baseUrl = await startChatServer({});
  const response = await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers: {
      Authorization: "Bearer valid-token",
      "Content-Type": "application/json",
    },
    body: "{invalid",
  });

  assert.equal(response.status, 400);
  assert.deepEqual(await response.json(), {
    error: "Request body must be valid JSON.",
  });
});

test("rejects empty and oversized messages", async () => {
  const baseUrl = await startChatServer({
    fetchImpl: async () => {
      throw new Error("Authentication should not be called.");
    },
  });

  for (const message of ["  ", "x".repeat(4001)]) {
    const response = await fetch(`${baseUrl}/api/chat`, {
      method: "POST",
      headers: {
        Authorization: "Bearer valid-token",
        "Content-Type": "application/json",
      },
      body: JSON.stringify({ message }),
    });
    assert.equal(response.status, 400);
  }
});

test("limits chat requests to 20 per minute", async () => {
  const baseUrl = await startChatServer({});
  const responses = [];

  for (let requestNumber = 0; requestNumber < 21; requestNumber += 1) {
    responses.push(
      await fetch(`${baseUrl}/api/chat`, {
        method: "POST",
        headers: {
          Authorization: "Bearer valid-token",
          "Content-Type": "application/json",
        },
        body: JSON.stringify({ message: "Hello" }),
      }),
    );
  }

  assert.equal(responses[19].status, 200);
  assert.equal(responses[20].status, 429);
});

test("creates support tickets for the authenticated user and redacts payment secrets", async () => {
  const pool = createPool();
  const baseUrl = await startChatServer({
    pool,
    fetchImpl: async (url) => {
      if (url.endsWith("/api/auth/me")) {
        return Response.json({ id: 73, role: "Customer" });
      }
      if (url.endsWith("/api/cart")) {
        return Response.json({
          restaurantId: null,
          restaurantName: null,
          items: [],
          subtotal: 0,
          deliveryFee: 0,
          total: 0,
        });
      }
      throw new Error(`Unexpected API request: ${url}`);
    },
    runAgent: async (_history, options) => {
      const ticket = await options.createSupportTicket({
        subject: "Payment issue",
        message: "Card 4111 1111 1111 1111, CVV: 123, OTP 123456",
      });
      return `Ticket ${ticket.ticketId} created.`;
    },
  });

  const response = await fetch(`${baseUrl}/api/chat`, {
    method: "POST",
    headers: {
      Authorization: "Bearer customer-token",
      "Content-Type": "application/json",
    },
    body: JSON.stringify({ message: "Please contact support." }),
  });

  assert.equal(response.status, 200);
  assert.deepEqual(pool.tickets, [{
    id: "1",
    userId: 73,
    subject: "Payment issue",
    message: "Card [REDACTED CARD NUMBER], [REDACTED SECURITY CODE], [REDACTED ONE-TIME CODE]",
  }]);
  assert.deepEqual((await response.json()).cart, {
    restaurantId: null,
    restaurantName: null,
    items: [],
    subtotal: 0,
    deliveryFee: 0,
    total: 0,
  });
});

function fakeAi(functionCall, inspectToolResult = () => {}) {
  let turn = 0;
  return {
    models: {
      async generateContent(request) {
        turn += 1;
        if (turn === 1) {
          return {
            functionCalls: [functionCall],
            candidates: [{ content: { role: "model", parts: [] } }],
          };
        }
        inspectToolResult(request);
        return { text: "Done." };
      },
    },
  };
}

test("retries Gemini requests once after a deadline error", async () => {
  let attempts = 0;
  const ai = {
    models: {
      async generateContent() {
        attempts += 1;
        if (attempts === 1) {
          throw new Error(JSON.stringify({
            error: { code: 504, status: "DEADLINE_EXCEEDED" },
          }));
        }
        return { text: "Recovered reply." };
      },
    },
  };

  const reply = await runAgent([{ role: "user", text: "Hello" }], { ai });

  assert.equal(reply, "Recovered reply.");
  assert.equal(attempts, 2);
});

test("does not retry other Gemini errors", async () => {
  let attempts = 0;
  const ai = {
    models: {
      async generateContent() {
        attempts += 1;
        throw new Error("Invalid API key.");
      },
    },
  };

  await assert.rejects(
    runAgent([{ role: "user", text: "Hello" }], { ai }),
    /Invalid API key/,
  );
  assert.equal(attempts, 1);
});

test("uses the authenticated bearer token for cart operations", async () => {
  const operations = [
    { name: "getCart", args: {}, method: "GET", path: "/api/cart" },
    {
      name: "addToCart",
      args: { menuItemId: 12, quantity: 2 },
      method: "POST",
      path: "/api/cart/items",
      body: { menuItemId: 12, quantity: 2 },
    },
    {
      name: "updateCartItem",
      args: { menuItemId: 12, quantity: 3 },
      method: "PUT",
      path: "/api/cart/items/12",
      body: { quantity: 3 },
    },
    {
      name: "removeCartItem",
      args: { menuItemId: 12 },
      method: "DELETE",
      path: "/api/cart/items/12",
    },
    { name: "clearCart", args: {}, method: "DELETE", path: "/api/cart" },
  ];

  for (const operation of operations) {
    let request;
    const fetchImpl = async (url, options) => {
      request = { url, options };
      return options.method === "DELETE" && operation.name === "removeCartItem"
        ? new Response(null, { status: 204 })
        : Response.json({ items: [] });
    };
    const reply = await runAgent(
      [{ role: "user", text: "Apply this cart action." }],
      {
        ai: fakeAi({ id: "call-1", name: operation.name, args: operation.args }),
        userToken: "private-user-token",
        fetchImpl,
      },
    );

    assert.equal(reply, "Done.");
    assert.equal(request.url, `http://localhost:5151${operation.path}`);
    assert.equal(request.options.method, operation.method);
    assert.equal(request.options.headers.Authorization, "Bearer private-user-token");
    if (operation.body) {
      assert.deepEqual(JSON.parse(request.options.body), operation.body);
    }
  }
});

test("recommendation tool accepts at most two available items outside the cart", async () => {
  let returnedToolResponse;
  const fetchImpl = async (url) => {
    if (url.endsWith("/api/cart")) {
      return Response.json({ restaurantId: 7, items: [{ menuItemId: 1 }] });
    }
    if (url.endsWith("/api/restaurants/7/menu-items?isAvailable=true")) {
      return Response.json([
        { menuItemId: 1, title: "In cart", isAvailable: true },
        { menuItemId: 2, title: "Fries", isAvailable: true },
        { menuItemId: 3, title: "Drink", isAvailable: true },
        { menuItemId: 4, title: "Unavailable", isAvailable: false },
      ]);
    }
    throw new Error(`Unexpected API request: ${url}`);
  };
  const response = await runAgent(
    [{ role: "user", text: "Recommend two complements." }],
    {
      ai: fakeAi(
        { id: "call-1", name: "recommendItems", args: { menuItemIds: [2, 3] } },
        (request) => {
          returnedToolResponse = request.contents.at(-1).parts[0].functionResponse.response;
        },
      ),
      userToken: "private-user-token",
      fetchImpl,
    },
  );

  assert.equal(response, "Done.");
  assert.deepEqual(
    returnedToolResponse.result.recommendations.map((item) => item.menuItemId),
    [2, 3],
  );
});

test("rejects unavailable recommendation IDs and lists longer than two", async () => {
  for (const menuItemIds of [[2, 3, 5], [4]]) {
    let returnedToolResponse;
    const fetchImpl = async (url) => {
      if (url.endsWith("/api/cart")) {
        return Response.json({ restaurantId: 7, items: [{ menuItemId: 1 }] });
      }
      if (url.endsWith("/api/restaurants/7/menu-items?isAvailable=true")) {
        return Response.json([
          { menuItemId: 2, title: "Fries", isAvailable: true },
          { menuItemId: 4, title: "Unavailable", isAvailable: false },
        ]);
      }
      throw new Error(`Unexpected API request: ${url}`);
    };
    await runAgent(
      [{ role: "user", text: "Recommend items." }],
      {
        ai: fakeAi(
          { id: "call-1", name: "recommendItems", args: { menuItemIds } },
          (request) => {
            returnedToolResponse = request.contents.at(-1).parts[0].functionResponse.response;
          },
        ),
        userToken: "private-user-token",
        fetchImpl,
      },
    );
    assert.ok(returnedToolResponse.error);
  }
});
