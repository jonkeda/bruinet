//! Bruinet's app bridge for an axum app: the part inside the app under test.
//!
//! The protocol is Bruinet's `docs/migrate/app-bridge.md`. A test build of the app puts the
//! bridge around its router:
//!
//! ```text
//! let router = match Bridge::from_env("axum") {
//!     Some(bridge) => bridge.seed("default", move || load_the_seed_data(pool.clone())).install(router),
//!     None => router,
//! };
//! ```
//!
//! An app that reads a clock gives a function that sets it, and the bridge then answers
//! `state.clock`: `.clock(move |unix| { ...; Ok(()) })`, with `None` for the real clock.
//!
//! Three things keep it out of production:
//!
//! - it is a crate of its own, which only a test build of an app depends on;
//! - [`Bridge::from_env`] gives nothing unless the app was started with `BRUINET_BRIDGE=1`;
//! - with `BRUINET_BRIDGE_KEY` set, every request to it needs that key; without one, only a
//!   request from this machine is answered, when the app tells who is asking (see
//!   [`Bridge::install`]).

use std::collections::{HashMap, VecDeque};
use std::future::Future;
use std::net::SocketAddr;
use std::pin::Pin;
use std::sync::{Arc, Mutex, PoisonError};

use axum::Router;
use axum::body::Body;
use axum::extract::{ConnectInfo, Request, State};
use axum::http::{HeaderMap, HeaderValue, Method, StatusCode, header};
use axum::middleware::{self, Next};
use axum::response::Response;
use axum::routing::any;
use serde_json::{Value, json};

/// The path every verb is under.
pub const BASE: &str = "/_bruinet";

/// The protocol version this part speaks.
pub const PROTOCOL: u32 = 1;

/// Which app of a migration this part is in: axum is the new side of the pair.
pub const SIDE: &str = "new";

/// The header that carries the name of the running test.
pub const TEST_HEADER: &str = "x-bruinet-test";

/// The cookie that carries it, for a head that cannot set a header.
pub const TEST_COOKIE: &str = "bruinet-test";

/// The header that carries the key of a bridge that asks for one.
pub const KEY_HEADER: &str = "x-bruinet-key";

/// The newest tests are kept, and so many requests of each.
pub const TESTS_KEPT: usize = 200;
pub const REQUESTS_KEPT: usize = 1000;

/// The name of the running test, for the app's own handlers: a request extension.
#[derive(Clone, Debug, PartialEq, Eq)]
pub struct TestName(pub String);

type Loading = Pin<Box<dyn Future<Output = Result<(), String>> + Send>>;
type Seed = Arc<dyn Fn() -> Loading + Send + Sync>;
type Clock = Arc<dyn Fn(Option<u64>) -> Result<(), String> + Send + Sync>;

/// The bridge of one app.
#[derive(Clone)]
pub struct Bridge {
    inner: Arc<Inner>,
}

struct Inner {
    name: String,
    key: Option<String>,
    seeds: Vec<(String, Seed)>,
    clock: Option<Clock>,
    records: Mutex<Records>,
}

#[derive(Default)]
struct Records {
    // The oldest test first.
    order: VecDeque<String>,
    requests: HashMap<String, Vec<(String, String)>>,
}

impl Bridge {
    /// The bridge, when the app was started with `BRUINET_BRIDGE=1`; nothing otherwise. The key
    /// is `BRUINET_BRIDGE_KEY`, when that is set.
    pub fn from_env(name: &str) -> Option<Self> {
        Self::from_values(
            name,
            std::env::var("BRUINET_BRIDGE").ok().as_deref(),
            std::env::var("BRUINET_BRIDGE_KEY").ok().as_deref(),
        )
    }

    /// What [`Bridge::from_env`] decides, from the two values: a bridge only for exactly `1`.
    pub fn from_values(name: &str, bridge: Option<&str>, key: Option<&str>) -> Option<Self> {
        let key = key.filter(|key| !key.is_empty()).map(str::to_owned);
        (bridge == Some("1")).then(|| Self::new(name, key))
    }

    /// A bridge whatever the environment says: for this crate's tests and an app's own.
    pub fn new(name: &str, key: Option<String>) -> Self {
        Self {
            inner: Arc::new(Inner {
                name: name.to_owned(),
                key,
                seeds: Vec::new(),
                clock: None,
                records: Mutex::new(Records::default()),
            }),
        }
    }

    /// Adds a seed that `state.reset` can load. Call it before [`Bridge::install`].
    #[must_use]
    pub fn seed<Load, Loaded>(self, name: &str, load: Load) -> Self
    where
        Load: Fn() -> Loaded + Send + Sync + 'static,
        Loaded: Future<Output = Result<(), String>> + Send + 'static,
    {
        let inner = &self.inner;
        let mut seeds = inner.seeds.clone();
        seeds.push((
            name.to_owned(),
            Arc::new(move || Box::pin(load()) as Loading),
        ));
        Self {
            inner: Arc::new(Inner {
                name: inner.name.clone(),
                key: inner.key.clone(),
                seeds,
                clock: inner.clock.clone(),
                records: Mutex::new(Records::default()),
            }),
        }
    }

    /// Gives the bridge the app's own way to set its clock, and with it the verb `state.clock`:
    /// `Some(unix)` makes the app's clock stand still at that second since 1970, `None` puts the
    /// real clock back. The bridge knows nothing of the app's clock but this. Call it before
    /// [`Bridge::install`].
    #[must_use]
    pub fn clock<Set>(self, set: Set) -> Self
    where
        Set: Fn(Option<u64>) -> Result<(), String> + Send + Sync + 'static,
    {
        let inner = &self.inner;
        Self {
            inner: Arc::new(Inner {
                name: inner.name.clone(),
                key: inner.key.clone(),
                seeds: inner.seeds.clone(),
                clock: Some(Arc::new(set)),
                records: Mutex::new(Records::default()),
            }),
        }
    }

    /// Puts the bridge around an app's router: its verbs under `/_bruinet`, and every other
    /// request recorded under the name of the test it carries.
    ///
    /// A bridge without a key answers this machine only. It can tell who is asking only when the
    /// app is served with `into_make_service_with_connect_info::<SocketAddr>()`; an app that is
    /// not gets every request to the bridge refused, until it is started with a key.
    pub fn install(self, app: Router) -> Router {
        let verbs = Router::new()
            .route(BASE, any(verb))
            .route("/_bruinet/{*verb}", any(verb))
            .with_state(self.clone());
        // Around everything, so that an address the app does not know is recorded too.
        app.merge(verbs)
            .layer(middleware::from_fn_with_state(self, record))
    }

    /// What was recorded under a test's name: method and path, in order.
    pub fn requests(&self, test: &str) -> Vec<(String, String)> {
        self.records()
            .requests
            .get(test)
            .cloned()
            .unwrap_or_default()
    }

    fn records(&self) -> std::sync::MutexGuard<'_, Records> {
        self.inner
            .records
            .lock()
            .unwrap_or_else(PoisonError::into_inner)
    }

    fn remember(&self, test: &str, method: &Method, path: &str) {
        let mut records = self.records();
        if !records.requests.contains_key(test) {
            records.order.push_back(test.to_owned());
            while records.order.len() > TESTS_KEPT {
                if let Some(oldest) = records.order.pop_front() {
                    records.requests.remove(&oldest);
                }
            }
        }

        let requests = records.requests.entry(test.to_owned()).or_default();
        if requests.len() < REQUESTS_KEPT {
            // The method and the path, and nothing else of the request.
            requests.push((method.as_str().to_owned(), path.to_owned()));
        }
    }
}

/// The name of the running test a request carries: the header first, then the cookie.
pub fn test_of(headers: &HeaderMap) -> Option<String> {
    let header = headers
        .get(TEST_HEADER)
        .and_then(|value| value.to_str().ok());
    if let Some(name) = header.filter(|name| !name.is_empty()) {
        return Some(name.to_owned());
    }

    headers
        .get_all(header::COOKIE)
        .iter()
        .filter_map(|line| line.to_str().ok())
        .flat_map(|line| line.split(';'))
        .filter_map(|pair| pair.trim().split_once('='))
        .find(|(name, _)| *name == TEST_COOKIE)
        // The value as it is, but for one pair of quotes around it: as every part reads it.
        .map(|(_, value)| {
            value
                .strip_prefix('"')
                .and_then(|value| value.strip_suffix('"'))
                .unwrap_or(value)
        })
        .filter(|value| !value.is_empty())
        .map(str::to_owned)
}

async fn record(State(bridge): State<Bridge>, mut request: Request, next: Next) -> Response {
    let path = request.uri().path();
    let own = path == BASE
        || path
            .strip_prefix(BASE)
            .is_some_and(|rest| rest.starts_with('/'));
    if let Some(test) = test_of(request.headers()).filter(|_| !own) {
        bridge.remember(&test, request.method(), request.uri().path());
        request.extensions_mut().insert(TestName(test));
    }

    next.run(request).await
}

async fn verb(State(bridge): State<Bridge>, request: Request) -> Response {
    let (status, body) = answer(&bridge, request).await;
    let mut response = Response::new(Body::from(body.to_string()));
    *response.status_mut() = status;
    let headers = response.headers_mut();
    headers.insert(
        header::CONTENT_TYPE,
        HeaderValue::from_static("application/json"),
    );
    headers.insert(header::CACHE_CONTROL, HeaderValue::from_static("no-store"));
    response
}

async fn answer(bridge: &Bridge, request: Request) -> (StatusCode, Value) {
    if let Some(refused) = refuse(bridge, &request) {
        return refused;
    }

    let path = request.uri().path().to_owned();
    let read = request.method() == Method::GET;
    let not_a_read = || {
        (
            StatusCode::METHOD_NOT_ALLOWED,
            error("This verb is a read: ask it with GET."),
        )
    };
    match path.strip_prefix(BASE).unwrap_or_default() {
        "" => {
            if read {
                describe(bridge)
            } else {
                not_a_read()
            }
        }
        "/test" => {
            if read {
                (
                    StatusCode::OK,
                    json!({ "test": test_of(request.headers()) }),
                )
            } else {
                not_a_read()
            }
        }
        "/requests" => {
            if read {
                requests(bridge, request.uri().query())
            } else {
                not_a_read()
            }
        }
        "/state/reset" if !bridge.inner.seeds.is_empty() => {
            if request.method() == Method::POST {
                reset(bridge, request).await
            } else {
                (
                    StatusCode::METHOD_NOT_ALLOWED,
                    error("state.reset is a change: ask it with POST."),
                )
            }
        }
        "/state/clock" if bridge.inner.clock.is_some() => {
            if request.method() == Method::POST {
                set_clock(bridge, request).await
            } else {
                (
                    StatusCode::METHOD_NOT_ALLOWED,
                    error("state.clock is a change: ask it with POST."),
                )
            }
        }
        _ => (
            StatusCode::NOT_FOUND,
            error(&format!("The bridge has no verb at {path}.")),
        ),
    }
}

fn refuse(bridge: &Bridge, request: &Request) -> Option<(StatusCode, Value)> {
    if let Some(key) = &bridge.inner.key {
        let given = request
            .headers()
            .get(KEY_HEADER)
            .map(HeaderValue::as_bytes)
            .unwrap_or_default();
        return (!same(given, key.as_bytes())).then(|| {
            (
                StatusCode::UNAUTHORIZED,
                error("The bridge's key is missing or wrong (X-Bruinet-Key)."),
            )
        });
    }

    // Without a key, only this machine is answered. When the app does not tell who is asking,
    // nobody is: a gate that cannot see does not open.
    let asking = request.extensions().get::<ConnectInfo<SocketAddr>>();
    let here = asking.is_some_and(|ConnectInfo(address)| address.ip().is_loopback());
    (!here).then(|| {
        (
            StatusCode::FORBIDDEN,
            error("A bridge without a key answers this machine only, and only when the app is served with connect info. Start the app with BRUINET_BRIDGE_KEY."),
        )
    })
}

// Compared in the same time whatever differs, so the key cannot be found a byte at a time.
fn same(given: &[u8], key: &[u8]) -> bool {
    given.len() == key.len()
        && given
            .iter()
            .zip(key)
            .fold(0, |differs, (a, b)| differs | (a ^ b))
            == 0
}

fn describe(bridge: &Bridge) -> (StatusCode, Value) {
    let mut verbs = vec![
        json!({ "name": "describe", "kind": "read" }),
        json!({ "name": "test", "kind": "read" }),
        json!({ "name": "requests", "kind": "read" }),
    ];
    if !bridge.inner.seeds.is_empty() {
        verbs.push(json!({ "name": "state.reset", "kind": "change" }));
    }
    if bridge.inner.clock.is_some() {
        verbs.push(json!({ "name": "state.clock", "kind": "change" }));
    }

    let seeds: Vec<&str> = bridge
        .inner
        .seeds
        .iter()
        .map(|(name, _)| name.as_str())
        .collect();
    (
        StatusCode::OK,
        json!({ "protocol": PROTOCOL, "bridge": bridge.inner.name, "side": SIDE, "verbs": verbs, "seeds": seeds }),
    )
}

fn requests(bridge: &Bridge, query: Option<&str>) -> (StatusCode, Value) {
    let asked = query
        .unwrap_or_default()
        .split('&')
        .filter_map(|pair| pair.split_once('='))
        .find(|(name, value)| *name == "test" && !value.is_empty())
        .map(|(_, value)| unescape(value));
    let Some(test) = asked else {
        return (
            StatusCode::BAD_REQUEST,
            error("Say which test: ?test=<name>."),
        );
    };
    let seen: Vec<Value> = bridge
        .requests(&test)
        .into_iter()
        .map(|(method, path)| json!({ "method": method, "path": path }))
        .collect();
    (StatusCode::OK, json!({ "test": test, "requests": seen }))
}

async fn reset(bridge: &Bridge, request: Request) -> (StatusCode, Value) {
    let names = || {
        let names: Vec<&str> = bridge
            .inner
            .seeds
            .iter()
            .map(|(name, _)| name.as_str())
            .collect();
        names.join(", ")
    };
    let sent = match sent(request).await {
        Ok(sent) => sent,
        Err(refused) => return refused,
    };
    let Some(seed) = sent
        .get("seed")
        .and_then(Value::as_str)
        .filter(|seed| !seed.is_empty())
    else {
        return (
            StatusCode::BAD_REQUEST,
            error(&format!("Name a seed: one of {}.", names())),
        );
    };
    let Some((_, load)) = bridge.inner.seeds.iter().find(|(name, _)| name == seed) else {
        return (
            StatusCode::BAD_REQUEST,
            error(&format!(
                "There is no seed '{seed}': the seeds are {}.",
                names()
            )),
        );
    };
    match load().await {
        Ok(()) => (StatusCode::OK, json!({ "seed": seed })),
        Err(why) => (
            StatusCode::INTERNAL_SERVER_ERROR,
            error(&format!("The seed '{seed}' could not be loaded: {why}")),
        ),
    }
}

async fn set_clock(bridge: &Bridge, request: Request) -> (StatusCode, Value) {
    let Some(set) = &bridge.inner.clock else {
        return (
            StatusCode::NOT_FOUND,
            error("The bridge has no verb state.clock."),
        );
    };
    let sent = match sent(request).await {
        Ok(sent) => sent,
        Err(refused) => return refused,
    };
    let Some(asked) = sent.get("unix") else {
        return (
            StatusCode::BAD_REQUEST,
            error("Say the second: {\"unix\": <seconds since 1970>}, or null for the real clock."),
        );
    };
    // A whole number, as JSON writes one: not true, not 1.0, not "1".
    let unix = match asked {
        Value::Null => None,
        Value::Number(number) if number.is_u64() => number.as_u64(),
        _ => {
            return (
                StatusCode::BAD_REQUEST,
                error("unix is a whole number of seconds since 1970, not below 0, or null."),
            );
        }
    };
    match set(unix) {
        Ok(()) => (StatusCode::OK, json!({ "unix": unix })),
        Err(why) => (
            StatusCode::INTERNAL_SERVER_ERROR,
            error(&format!("The clock could not be set: {why}")),
        ),
    }
}

// The JSON a change was sent; `{}` for no body.
async fn sent(request: Request) -> Result<Value, (StatusCode, Value)> {
    let Ok(body) = axum::body::to_bytes(request.into_body(), 64 * 1024).await else {
        return Err((
            StatusCode::BAD_REQUEST,
            error("The body could not be read."),
        ));
    };
    if body.is_empty() {
        return Ok(json!({}));
    }

    serde_json::from_slice(&body)
        .map_err(|_| (StatusCode::BAD_REQUEST, error("The body is not JSON.")))
}

fn error(text: &str) -> Value {
    json!({ "error": text })
}

// A name in a query: `%41` is a byte and `+` is a space. What is not a full escape stays.
fn unescape(text: &str) -> String {
    let bytes = text.as_bytes();
    let mut out = Vec::with_capacity(bytes.len());
    let mut at = 0;
    while at < bytes.len() {
        let escaped = (bytes[at] == b'%')
            .then(|| text.get(at + 1..at + 3))
            .flatten()
            .and_then(|hex| u8::from_str_radix(hex, 16).ok());
        match (bytes[at], escaped) {
            (_, Some(byte)) => {
                out.push(byte);
                at += 3;
            }
            (b'+', None) => {
                out.push(b' ');
                at += 1;
            }
            (byte, None) => {
                out.push(byte);
                at += 1;
            }
        }
    }

    String::from_utf8_lossy(&out).into_owned()
}
