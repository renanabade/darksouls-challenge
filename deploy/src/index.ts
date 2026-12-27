import { Container, getContainer } from '@cloudflare/containers';

interface Env {
  SERVER: DurableObjectNamespace<Server>;
  VERSION: WorkerVersionMetadata;
  JWT_SECRET: string;
  DATABASE_URL: string;
  DATABASE_USERNAME: string;
  DATABASE_PASSWORD: string;
  /** The always-on server, reached through a Cloudflare Tunnel. Empty: every request goes to the container. */
  ORIGIN_URL: string;
  /** Proves to the origin that a request comes from this Worker: it refuses anything without it. */
  ORIGIN_SECRET: string;
}

/**
 * The Spring server. It sleeps two minutes after its last request: memory is billed while it is awake, and a player who generates a
 * challenge and goes to play needs nothing more from it. The site itself is static assets, which never wake it. Since ADR 0020 it is the
 * spare: it only wakes when the always-on origin does not answer.
 */
export class Server extends Container<Env> {
  defaultPort = 8080;
  sleepAfter = '2m';
  enableInternet = true;

  constructor(ctx: DurableObjectState<{}>, env: Env) {
    super(ctx, env);
    this.envVars = {
      JWT_SECRET: env.JWT_SECRET,
      SPRING_DATASOURCE_URL: env.DATABASE_URL,
      SPRING_DATASOURCE_USERNAME: env.DATABASE_USERNAME,
      SPRING_DATASOURCE_PASSWORD: env.DATABASE_PASSWORD,

      // Every request reaches the container from this Worker: the player's address is what Cloudflare says it is.
      RATE_LIMITS_CLIENT_HEADER: 'CF-Connecting-IP',
    };
  }
}

/**
 * Public answers that do not change, kept at the edge so they do not wake the server, in seconds. A code always makes the same
 * challenge, and the options are the data's, so both last until the next deploy: the cache key carries the version.
 */
const CACHED: Record<string, number> = {
  '/api/options': 24 * 60 * 60,
  '/api/previews': 24 * 60 * 60,
  '/api/ranking': 30,
};

/** What Cloudflare answers when a tunnel or its origin is down, and what a proxy answers when the server behind it is. */
const UNREACHABLE = new Set([502, 503, 504, 520, 521, 522, 523, 524, 525, 526, 530]);

/** Once the origin fails, this isolate leaves it alone for a while, so players do not each wait for it to fail again. */
const ORIGIN_RETRY_MS = 30_000;

/** Longer than any answer the server gives: generating is a job the page polls for, not a request that waits. */
const ORIGIN_TIMEOUT_MS = 20_000;

let originDownUntil = 0;

/**
 * Asks the always-on origin, and returns null when it cannot answer, so the container answers instead. The body is read once beforehand,
 * because a request's body can only be sent once.
 */
async function fromOrigin(request: Request, body: ArrayBuffer | null, env: Env): Promise<Response | null> {
  if (!env.ORIGIN_URL || !env.ORIGIN_SECRET || Date.now() < originDownUntil) return null;

  const url = new URL(request.url);
  const headers = new Headers(request.headers);
  headers.set('X-Origin-Secret', env.ORIGIN_SECRET);
  // The origin's rate limits read the player from here; the request reaching it comes from this Worker, not from the player.
  headers.set('X-Player-IP', request.headers.get('CF-Connecting-IP') ?? '');
  try {
    const response = await fetch(new URL(url.pathname + url.search, env.ORIGIN_URL), {
      method: request.method,
      headers,
      body,
      redirect: 'manual',
      signal: AbortSignal.timeout(ORIGIN_TIMEOUT_MS),
    });
    if (!UNREACHABLE.has(response.status)) return withServedBy(response, 'origin');
    console.warn(`origin answered ${response.status}, using the container`);
  } catch (error) {
    console.warn(`origin failed (${error}), using the container`);
  }
  originDownUntil = Date.now() + ORIGIN_RETRY_MS;
  return null;
}

/** Says which server answered, to check the fallback from outside. */
function withServedBy(response: Response, by: 'origin' | 'container'): Response {
  const copy = new Response(response.body, response);
  copy.headers.set('X-Served-By', by);
  return copy;
}

/** The origin when it answers, the container when it does not. */
async function serve(request: Request, env: Env): Promise<Response> {
  const body = request.method === 'GET' || request.method === 'HEAD' ? null : await request.arrayBuffer();
  const answer = await fromOrigin(request, body, env);
  if (answer) return answer;
  const response = await getContainer(env.SERVER).fetch(new Request(request, { body }));
  return withServedBy(response, 'container');
}

export default {
  async fetch(request: Request, env: Env, ctx: ExecutionContext): Promise<Response> {
    const url = new URL(request.url);
    // Whoever plays and whoever watches a run must meet in one process, and the container is the only one that is always the same
    // (ADR 0024). Its answer goes back untouched: a WebSocket does not survive being rebuilt.
    if (url.pathname.startsWith('/api/live/')) return getContainer(env.SERVER).fetch(request);

    const seconds = CACHED[url.pathname];
    if (request.method !== 'GET' || seconds === undefined || request.headers.has('Authorization')) return serve(request, env);

    const key = new URL(url);
    key.searchParams.set('version', env.VERSION.id);
    const cache = caches.default;
    const kept = await cache.match(key.toString());
    if (kept) return kept;

    const response = await serve(request, env);
    if (response.status !== 200) return response;

    // The player gets the server's own headers; only the copy kept here says how long it lasts.
    const copy = new Response(response.clone().body, response);
    copy.headers.set('Cache-Control', `public, max-age=${seconds}`);
    copy.headers.delete('Set-Cookie');
    ctx.waitUntil(cache.put(key.toString(), copy));
    return response;
  },
} satisfies ExportedHandler<Env>;
