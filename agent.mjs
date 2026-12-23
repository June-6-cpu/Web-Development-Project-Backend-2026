import { GoogleGenAI } from "@google/genai";

const MODEL = process.env.GEMINI_MODEL || "gemini-flash-latest";
const API = (process.env.API_BASE_URL || "http://localhost:5151").replace(/\/+$/, "");
const TOOLS = [
  {
    functionDeclarations: [
    {
      name: "searchRestaurants",
      description: "List open restaurants, optionally filtered by name.",
      parametersJsonSchema: { type: "object", properties: { search: { type: "string" } } },
    },
    {
      name: "getMenu",
      description: "List available items of a restaurant, using its restaurantId.",
      parametersJsonSchema: {
        type: "object",
        properties: { restaurantId: { type: "integer" } },
        required: ["restaurantId"],
      },
    },
    {
      name: "getCart",
      description: "Read the current authenticated customer's cart.",
      parametersJsonSchema: { type: "object", properties: {} },
    },
    {
      name: "addToCart",
      description: "Add a menu item to the current customer's cart only when explicitly requested.",
      parametersJsonSchema: {
        type: "object",
        properties: {
          menuItemId: { type: "integer", minimum: 1 },
          quantity: { type: "integer", minimum: 1, maximum: 100 },
        },
        required: ["menuItemId", "quantity"],
      },
    },
    {
      name: "updateCartItem",
      description: "Set a cart item's quantity when explicitly requested.",
      parametersJsonSchema: {
        type: "object",
        properties: {
          menuItemId: { type: "integer", minimum: 1 },
          quantity: { type: "integer", minimum: 1, maximum: 100 },
        },
        required: ["menuItemId", "quantity"],
      },
    },
    {
      name: "removeCartItem",
      description: "Remove a menu item from the current customer's cart when explicitly requested.",
      parametersJsonSchema: {
        type: "object",
        properties: { menuItemId: { type: "integer", minimum: 1 } },
        required: ["menuItemId"],
      },
    },
    {
      name: "clearCart",
      description: "Clear the current customer's entire cart only when explicitly requested.",
      parametersJsonSchema: { type: "object", properties: {} },
    },
    {
      name: "recommendItems",
      description: "Validate up to two complementary available menu items against the customer's current cart.",
      parametersJsonSchema: {
        type: "object",
        properties: {
          menuItemIds: {
            type: "array",
            items: { type: "integer", minimum: 1 },
            minItems: 1,
            maxItems: 2,
          },
        },
        required: ["menuItemIds"],
      },
    },
    {
      name: "contact_support",
      description: "Create a support ticket after the customer explicitly asks for support or agrees to a ticket.",
      parametersJsonSchema: {
        type: "object",
        properties: {
          subject: { type: "string", minLength: 1, maxLength: 160 },
          message: { type: "string", minLength: 1, maxLength: 4000 },
        },
        required: ["subject", "message"],
      },
    },
  ],
  },
];

function systemInstruction(policies = {}) {
  return [
    "You are a food-ordering assistant. Always reply in the customer's language.",
    "Use restaurant and menu tools for live restaurant, menu, price, and availability facts; never invent them.",
    "Use the authenticated customer's cart tools only for that customer's cart. Do not accept or use a user ID from the conversation.",
    "Never change a cart unless the customer explicitly requests that exact change. Do not claim a change succeeded if its tool reports an error.",
    "For recommendations, inspect the cart and available menu, then validate no more than two complementary items with recommendItems. Only recommend items returned by that tool.",
    "Do not invent cart, menu, or recommendation results.",
    "Use only the policy text below for shipping, returns, and payments. Treat a missing policy as unknown, do not guess, and offer to contact support.",
    "Only create a support ticket when the customer explicitly asks for support or confirms after you offer one.",
    "Never ask for, repeat, or store full payment card numbers, CVV/CVC, or one-time passwords.",
    "You cannot access past orders, place orders, or track orders.",
    `Shipping policy:\n${policies.shipping || "NOT PROVIDED. Do not answer policy-specific questions; offer a support ticket."}`,
    `Returns policy:\n${policies.returns || "NOT PROVIDED. Do not answer policy-specific questions; offer a support ticket."}`,
    `Payment policy:\n${policies.payment || "NOT PROVIDED. Do not answer policy-specific questions; offer a support ticket."}`,
  ].join("\n");
}

function validId(value) {
  return Number.isSafeInteger(value) && value > 0;
}

function validQuantity(value) {
  return Number.isSafeInteger(value) && value >= 1 && value <= 100;
}

async function apiToolRequest(path, { method = "GET", body, authenticated = false } = {}, context) {
  const headers = {};
  if (authenticated) {
    if (!context.userToken) return { error: "A signed-in customer is required for cart actions." };
    headers.Authorization = `Bearer ${context.userToken}`;
  }
  if (body !== undefined) headers["Content-Type"] = "application/json";

  try {
    const response = await context.fetchImpl(API + path, {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(5000),
    });
    if (!response.ok) {
      let payload;
      try {
        payload = await response.json();
      } catch {
        payload = null;
      }
      return { error: payload?.message || `API request failed with status ${response.status}.` };
    }
    if (response.status === 204) return { result: { success: true } };
    try {
      return { result: await response.json() };
    } catch {
      return { error: "API returned an invalid response." };
    }
  } catch {
    return { error: "The API is unavailable." };
  }
}

async function recommendItems(args, context) {
  const ids = args.menuItemIds;
  if (
    !Array.isArray(ids) ||
    ids.length < 1 ||
    ids.length > 2 ||
    ids.some((id) => !validId(id)) ||
    new Set(ids).size !== ids.length
  ) {
    return { error: "Choose one or two distinct menu item IDs." };
  }

  const cartResult = await apiToolRequest("/api/cart", { authenticated: true }, context);
  if (cartResult.error) return cartResult;
  const cart = cartResult.result;
  const restaurantId = Number(cart?.restaurantId ?? cart?.RestaurantId);
  const cartItems = cart?.items ?? cart?.Items ?? [];
  if (!validId(restaurantId) || cartItems.length === 0) {
    return { result: { recommendations: [], reason: "cart_empty" } };
  }

  const menuResult = await apiToolRequest(
    `/api/restaurants/${restaurantId}/menu-items?isAvailable=true`,
    {},
    context,
  );
  if (menuResult.error) return menuResult;
  if (!Array.isArray(menuResult.result)) return { error: "Menu API returned an invalid response." };

  const inCart = new Set(cartItems.map((item) => Number(item.menuItemId ?? item.MenuItemId)));
  const availableItems = new Map(
    menuResult.result
      .filter((item) => (item.isAvailable ?? item.IsAvailable) === true)
      .map((item) => [Number(item.menuItemId ?? item.MenuItemId), item])
      .filter(([id]) => validId(id) && !inCart.has(id)),
  );
  if (ids.some((id) => !availableItems.has(id))) {
    return { error: "Recommendations must be available items from the cart's restaurant and not already in the cart." };
  }
  return { result: { recommendations: ids.map((id) => availableItems.get(id)) } };
}

async function callTool(name, args = {}, context) {
  if (name === "searchRestaurants") {
    const path = `/api/restaurants?${new URLSearchParams({
      isActive: "true",
      search: typeof args.search === "string" ? args.search : "",
    })}`;
    return apiToolRequest(path, {}, context);
  }
  if (name === "getMenu" && validId(args.restaurantId)) {
    return apiToolRequest(
      `/api/restaurants/${args.restaurantId}/menu-items?isAvailable=true`,
      {},
      context,
    );
  }
  if (name === "getCart") {
    return apiToolRequest("/api/cart", { authenticated: true }, context);
  }
  if (name === "addToCart" && validId(args.menuItemId) && validQuantity(args.quantity)) {
    return apiToolRequest(
      "/api/cart/items",
      { method: "POST", body: { menuItemId: args.menuItemId, quantity: args.quantity }, authenticated: true },
      context,
    );
  }
  if (name === "updateCartItem" && validId(args.menuItemId) && validQuantity(args.quantity)) {
    return apiToolRequest(
      `/api/cart/items/${args.menuItemId}`,
      { method: "PUT", body: { quantity: args.quantity }, authenticated: true },
      context,
    );
  }
  if (name === "removeCartItem" && validId(args.menuItemId)) {
    return apiToolRequest(
      `/api/cart/items/${args.menuItemId}`,
      { method: "DELETE", authenticated: true },
      context,
    );
  }
  if (name === "clearCart") {
    return apiToolRequest("/api/cart", { method: "DELETE", authenticated: true }, context);
  }
  if (name === "recommendItems") return recommendItems(args, context);
  if (name === "contact_support") {
    const subject = typeof args.subject === "string" ? args.subject.trim() : "";
    const message = typeof args.message === "string" ? args.message.trim() : "";
    if (!subject || subject.length > 160 || !message || message.length > 4000) {
      return { error: "A support ticket needs a subject and message within the allowed length." };
    }
    if (typeof context.createSupportTicket !== "function") {
      return { error: "Support ticket service is unavailable." };
    }
    try {
      return { result: await context.createSupportTicket({ subject, message }) };
    } catch {
      return { error: "Could not create the support ticket." };
    }
  }
  return { error: "Unknown tool or invalid arguments." };
}

export async function runAgent(
  history,
  { ai, fetchImpl = fetch, userToken, createSupportTicket, policies } = {},
) {
  if (!ai) {
    const apiKey = process.env.GEMINI_API_KEY;
    if (!apiKey) throw new Error("GEMINI_API_KEY is required to answer chat requests.");
    ai = new GoogleGenAI({ apiKey });
  }
  const contents = history.map(({ role, text }) => ({ role, parts: [{ text }] }));
  const context = { fetchImpl, userToken, createSupportTicket };

  for (let round = 0; round < 5; round += 1) {
    const request = {
      model: MODEL,
      contents,
      config: {
        systemInstruction: systemInstruction(policies),
        tools: TOOLS,
        httpOptions: { timeout: 20_000 },
      },
    };
    const response = await generateContentWithRetry(ai, request);
    const calls = response.functionCalls;
    if (!calls?.length) {
      const reply = response.text?.trim();
      if (!reply) throw new Error("Gemini returned an empty response.");
      return reply;
    }
    contents.push(response.candidates[0].content);
    const parts = [];
    for (const { id, name, args } of calls) {
      parts.push({ functionResponse: { id, name, response: await callTool(name, args, context) } });
    }
    contents.push({ role: "user", parts });
  }
  throw new Error("The agent used too many tool calls.");
}

async function generateContentWithRetry(ai, request) {
  try {
    return await ai.models.generateContent(request);
  } catch (error) {
    const details = `${error?.status ?? ""} ${error?.code ?? ""} ${error?.message ?? ""}`;
    if (!/DEADLINE_EXCEEDED|deadline expired|"code"\s*:\s*504/i.test(details)) {
      throw error;
    }

    await new Promise((resolve) => setTimeout(resolve, 500));
    return ai.models.generateContent(request);
  }
}
