//! The axum bridge part, around a router made for the test.
//!
//! These hold what the conformance suite cannot ask a running app: the gate, the answer to
//! another machine, and what is kept. The protocol itself is checked by `bruinet bridge check`.

use std::net::SocketAddr;
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::{Arc, Mutex};

use axum::Router;
use axum::body::Body;
use axum::extract::{ConnectInfo, Extension};
use axum::http::{Method, Request, StatusCode, header};
use axum::routing::get;
use bruinet_axum_bridge::{Bridge, REQUESTS_KEPT, TESTS_KEPT, TestName};
use http_body_util::BodyExt;
use serde_json::{Value, json};
use tower::ServiceExt;

async fn page(test: Option<Extension<TestName>>) -> String {
    format!("page for {:?}", test.map(|Extension(TestName(name))| name))
}

fn app() -> Router {
    Router::new()
        .route("/", get(page))
        .route("/create", get(page).post(page))
}

struct Ask {
    method: Method,
    path: &'static str,
    headers: Vec<(&'static str, &'static str)>,
    body: Option<Value>,
    from: Option<&'static str>,
}

fn ask(method: Method, path: &'static str) -> Ask {
    Ask {
        method,
        path,
        headers: Vec::new(),
        body: None,
        from: Some("127.0.0.1:4000"),
    }
}

impl Ask {
    fn header(mut self, name: &'static str, value: &'static str) -> Self {
        self.headers.push((name, value));
        self
    }

    fn body(mut self, body: Value) -> Self {
        self.body = Some(body);
        self
    }

    fn from(mut self, address: &'static str) -> Self {
        self.from = Some(address);
        self
    }

    /// As an app that is not served with connect info: nobody knows who is asking.
    fn by_nobody_known(mut self) -> Self {
        self.from = None;
        self
    }

    async fn of(self, app: &Router) -> (StatusCode, String, String) {
        let mut request = Request::builder().method(self.method).uri(self.path);
        for (name, value) in self.headers {
            request = request.header(name, value);
        }

        let mut request = request
            .body(
                self.body
                    .map_or_else(Body::empty, |body| Body::from(body.to_string())),
            )
            .unwrap();
        if let Some(address) = self.from {
            request
                .extensions_mut()
                .insert(ConnectInfo(address.parse::<SocketAddr>().unwrap()));
        }

        let response = app.clone().oneshot(request).await.unwrap();
        let kind = response
            .headers()
            .get(header::CONTENT_TYPE)
            .map_or("", |kind| kind.to_str().unwrap())
            .to_owned();
        let status = response.status();
        let text = String::from_utf8(
            response
                .into_body()
                .collect()
                .await
                .unwrap()
                .to_bytes()
                .to_vec(),
        )
        .unwrap();
        (status, kind, text)
    }

    async fn json(self, app: &Router) -> (StatusCode, Value) {
        let (status, _, text) = self.of(app).await;
        (status, serde_json::from_str(&text).unwrap())
    }
}

#[tokio::test]
async fn it_describes_itself_as_json_that_is_not_cached() {
    let app = Bridge::new("axum", None).install(app());

    let mut request = Request::get("/_bruinet").body(Body::empty()).unwrap();
    request
        .extensions_mut()
        .insert(ConnectInfo("127.0.0.1:4000".parse::<SocketAddr>().unwrap()));
    let response = app.clone().oneshot(request).await.unwrap();

    assert_eq!("application/json", response.headers()[header::CONTENT_TYPE]);
    assert_eq!("no-store", response.headers()[header::CACHE_CONTROL]);
    let (status, said) = ask(Method::GET, "/_bruinet").json(&app).await;
    assert_eq!(StatusCode::OK, status);
    assert_eq!(
        json!({"protocol": 1, "bridge": "axum", "side": "new", "seeds": [],
               "verbs": [{"name": "describe", "kind": "read"}, {"name": "test", "kind": "read"}, {"name": "requests", "kind": "read"}]}),
        said
    );
}

#[tokio::test]
async fn it_says_that_its_app_is_the_new_one_of_the_pair() {
    // Whatever the app calls its bridge: this part is in the axum app, and that is the new side.
    let plain = Bridge::new("axum", None).install(app());
    let named = Bridge::new("microblog", None)
        .seed("empty", || async { Ok(()) })
        .install(app());

    for app in [plain, named] {
        let (_, said) = ask(Method::GET, "/_bruinet").json(&app).await;
        assert_eq!(json!("new"), said["side"]);
    }
}

#[tokio::test]
async fn the_test_name_reaches_the_app_and_is_recorded() {
    let bridge = Bridge::new("axum", None);
    let app = bridge.clone().install(app());

    assert_eq!(
        "page for Some(\"t1\")",
        ask(Method::GET, "/create?title=secret")
            .header("x-bruinet-test", "t1")
            .of(&app)
            .await
            .2
    );
    assert_eq!(
        "page for Some(\"t1\")",
        ask(Method::POST, "/create")
            .header("cookie", "a=b; bruinet-test=t1")
            .of(&app)
            .await
            .2
    );
    assert_eq!("page for None", ask(Method::GET, "/").of(&app).await.2);
    // An address the app does not know is asked of it all the same, and its own "not found".
    assert_eq!(
        StatusCode::NOT_FOUND,
        ask(Method::GET, "/missing")
            .header("x-bruinet-test", "t1")
            .of(&app)
            .await
            .0
    );
    ask(Method::GET, "/_bruinet/test")
        .header("x-bruinet-test", "t1")
        .of(&app)
        .await;

    let (status, said) = ask(Method::GET, "/_bruinet/requests?test=t1")
        .json(&app)
        .await;
    assert_eq!(StatusCode::OK, status);
    assert_eq!(
        json!({"test": "t1", "requests": [{"method": "GET", "path": "/create"}, {"method": "POST", "path": "/create"}, {"method": "GET", "path": "/missing"}]}),
        said
    );
    assert_eq!(
        json!([]),
        ask(Method::GET, "/_bruinet/requests?test=t2")
            .json(&app)
            .await
            .1["requests"]
    );
    assert_eq!(
        StatusCode::BAD_REQUEST,
        ask(Method::GET, "/_bruinet/requests").of(&app).await.0
    );
    assert_eq!(3, bridge.requests("t1").len());
}

#[tokio::test]
async fn a_name_with_an_escape_is_the_name_it_stands_for() {
    let app = Bridge::new("axum", None).install(app());
    ask(Method::GET, "/")
        .header("x-bruinet-test", "a test/1")
        .of(&app)
        .await;

    let (_, said) = ask(Method::GET, "/_bruinet/requests?test=a+test%2F1")
        .json(&app)
        .await;

    assert_eq!(
        json!({"test": "a test/1", "requests": [{"method": "GET", "path": "/"}]}),
        said
    );
}

#[tokio::test]
async fn the_header_comes_before_the_cookie() {
    let app = Bridge::new("axum", None).install(app());

    let both = ask(Method::GET, "/_bruinet/test")
        .header("x-bruinet-test", "h")
        .header("cookie", "bruinet-test=c");
    assert_eq!(json!({"test": "h"}), both.json(&app).await.1);
    assert_eq!(
        json!({"test": "c"}),
        ask(Method::GET, "/_bruinet/test")
            .header("cookie", "bruinet-test=c")
            .json(&app)
            .await
            .1
    );
    assert_eq!(
        json!({"test": null}),
        ask(Method::GET, "/_bruinet/test")
            .header("cookie", "broken;;=")
            .json(&app)
            .await
            .1
    );
}

#[tokio::test]
async fn only_so_much_is_kept() {
    let bridge = Bridge::new("axum", None);
    let app = bridge.clone().install(app());
    for number in 0..TESTS_KEPT + 5 {
        let request = Request::get("/")
            .header("x-bruinet-test", format!("t{number}"))
            .body(Body::empty())
            .unwrap();
        app.clone().oneshot(request).await.unwrap();
    }
    for _ in 0..REQUESTS_KEPT + 5 {
        ask(Method::GET, "/")
            .header("x-bruinet-test", "busy")
            .of(&app)
            .await;
    }

    assert!(bridge.requests("t0").is_empty());
    // "busy" came last and pushed one more out.
    assert!(bridge.requests("t5").is_empty());
    assert_eq!(1, bridge.requests("t6").len());
    assert_eq!(REQUESTS_KEPT, bridge.requests("busy").len());
}

#[tokio::test]
async fn a_reset_loads_the_seed_it_names() {
    let loaded = Arc::new(AtomicUsize::new(0));
    let counted = loaded.clone();
    let app = Bridge::new("axum", None)
        .seed("empty", move || {
            let counted = counted.clone();
            async move {
                counted.fetch_add(1, Ordering::SeqCst);
                Ok(())
            }
        })
        .seed("broken", || async { Err("the table is locked".to_owned()) })
        .install(app());
    let reset = |body: Value| ask(Method::POST, "/_bruinet/state/reset").body(body);

    assert_eq!(
        (StatusCode::OK, json!({"seed": "empty"})),
        reset(json!({"seed": "empty"})).json(&app).await
    );
    assert_eq!(1, loaded.load(Ordering::SeqCst));

    assert_eq!(
        StatusCode::METHOD_NOT_ALLOWED,
        ask(Method::GET, "/_bruinet/state/reset").of(&app).await.0
    );
    assert_eq!(StatusCode::BAD_REQUEST, reset(json!({})).of(&app).await.0);
    assert_eq!(
        StatusCode::BAD_REQUEST,
        reset(json!({"seed": 7})).of(&app).await.0
    );
    assert_eq!(
        StatusCode::BAD_REQUEST,
        ask(Method::POST, "/_bruinet/state/reset").of(&app).await.0
    );
    assert_eq!(
        (
            StatusCode::BAD_REQUEST,
            json!({"error": "There is no seed 'winter': the seeds are empty, broken."})
        ),
        reset(json!({"seed": "winter"})).json(&app).await
    );
    assert_eq!(
        (
            StatusCode::INTERNAL_SERVER_ERROR,
            json!({"error": "The seed 'broken' could not be loaded: the table is locked"})
        ),
        reset(json!({"seed": "broken"})).json(&app).await
    );
    assert_eq!(1, loaded.load(Ordering::SeqCst));
    assert_eq!(
        json!(["empty", "broken"]),
        ask(Method::GET, "/_bruinet").json(&app).await.1["seeds"]
    );
}

#[tokio::test]
async fn a_bridge_without_seeds_has_no_reset() {
    let app = Bridge::new("axum", None).install(app());

    assert_eq!(
        StatusCode::NOT_FOUND,
        ask(Method::POST, "/_bruinet/state/reset")
            .body(json!({"seed": "empty"}))
            .of(&app)
            .await
            .0
    );
}

#[tokio::test]
async fn a_bridge_whose_app_gave_a_clock_sets_it_and_puts_the_real_one_back() {
    let told = Arc::new(Mutex::new(Vec::new()));
    let tells = told.clone();
    let app = Bridge::new("axum", None)
        .clock(move |unix| {
            tells.lock().unwrap().push(unix);
            Ok(())
        })
        .install(app());
    let clock = |body: Value| ask(Method::POST, "/_bruinet/state/clock").body(body);

    let verbs = ask(Method::GET, "/_bruinet").json(&app).await.1["verbs"].clone();
    assert_eq!(
        json!([{"name": "describe", "kind": "read"}, {"name": "test", "kind": "read"},
               {"name": "requests", "kind": "read"}, {"name": "state.clock", "kind": "change"}]),
        verbs
    );
    assert_eq!(
        (StatusCode::OK, json!({"unix": 1_796_211_922_u64})),
        clock(json!({"unix": 1_796_211_922_u64})).json(&app).await
    );
    assert_eq!(
        (StatusCode::OK, json!({"unix": 0})),
        clock(json!({"unix": 0})).json(&app).await
    );
    assert_eq!(
        (StatusCode::OK, json!({"unix": null})),
        clock(json!({"unix": null})).json(&app).await
    );
    assert_eq!(
        vec![Some(1_796_211_922), Some(0), None],
        *told.lock().unwrap()
    );
}

#[tokio::test]
async fn a_clock_that_cannot_be_set_is_refused_with_the_reason() {
    let told = Arc::new(AtomicUsize::new(0));
    let tells = told.clone();
    let app = Bridge::new("axum", None)
        .clock(move |_| {
            tells.fetch_add(1, Ordering::SeqCst);
            Ok(())
        })
        .install(app());
    let clock = |body: Value| ask(Method::POST, "/_bruinet/state/clock").body(body);

    assert_eq!(
        StatusCode::METHOD_NOT_ALLOWED,
        ask(Method::GET, "/_bruinet/state/clock").of(&app).await.0
    );
    for body in [
        json!({}),
        json!({"unix": "1796211922"}),
        json!({"unix": -1}),
        json!({"unix": 1.5}),
        json!({"unix": 1.0}),
        json!({"unix": true}),
        json!({"unix": [1]}),
        json!({"unix": 18_446_744_073_709_551_616.0}),
        json!({"seconds": 1}),
        json!([1]),
        json!("text"),
    ] {
        let (status, said) = clock(body.clone()).json(&app).await;
        assert_eq!(StatusCode::BAD_REQUEST, status, "{body}");
        assert!(said["error"].as_str().is_some_and(|text| !text.is_empty()));
    }

    assert_eq!(
        StatusCode::BAD_REQUEST,
        ask(Method::POST, "/_bruinet/state/clock").of(&app).await.0
    );
    let mut not_json = Request::post("/_bruinet/state/clock")
        .body(Body::from("{not json"))
        .unwrap();
    not_json
        .extensions_mut()
        .insert(ConnectInfo("127.0.0.1:4000".parse::<SocketAddr>().unwrap()));
    assert_eq!(
        StatusCode::BAD_REQUEST,
        app.clone().oneshot(not_json).await.unwrap().status()
    );
    assert_eq!(0, told.load(Ordering::SeqCst));

    let stuck = Bridge::new("axum", None)
        .clock(|_| Err("the clock is stuck".to_owned()))
        .install(self::app());
    assert_eq!(
        (
            StatusCode::INTERNAL_SERVER_ERROR,
            json!({"error": "The clock could not be set: the clock is stuck"})
        ),
        clock(json!({"unix": 1})).json(&stuck).await
    );
}

#[tokio::test]
async fn a_bridge_whose_app_gave_no_clock_has_no_clock_verb() {
    let app = Bridge::new("axum", None)
        .seed("empty", || async { Ok(()) })
        .install(app());

    for method in [Method::POST, Method::GET] {
        assert_eq!(
            StatusCode::NOT_FOUND,
            ask(method, "/_bruinet/state/clock")
                .body(json!({"unix": 1}))
                .of(&app)
                .await
                .0
        );
    }
    let verbs = ask(Method::GET, "/_bruinet").json(&app).await.1["verbs"].clone();
    assert!(!verbs.to_string().contains("state.clock"));
}

#[tokio::test]
async fn a_clock_and_seeds_are_kept_whichever_is_given_first() {
    let first = Bridge::new("axum", None)
        .clock(|_| Ok(()))
        .seed("empty", || async { Ok(()) })
        .install(app());
    let second = Bridge::new("axum", None)
        .seed("empty", || async { Ok(()) })
        .clock(|_| Ok(()))
        .install(app());

    for app in [first, second] {
        let said = ask(Method::GET, "/_bruinet").json(&app).await.1;
        assert_eq!(json!(["empty"]), said["seeds"]);
        assert_eq!(
            json!([{"name": "state.reset", "kind": "change"}, {"name": "state.clock", "kind": "change"}]),
            json!(said["verbs"].as_array().unwrap()[3..])
        );
    }
}

#[tokio::test]
async fn what_is_no_verb_and_what_is_asked_the_wrong_way() {
    let app = Bridge::new("axum", None).install(app());

    assert_eq!(
        (
            StatusCode::NOT_FOUND,
            json!({"error": "The bridge has no verb at /_bruinet/nothing."})
        ),
        ask(Method::GET, "/_bruinet/nothing").json(&app).await
    );
    assert_eq!(
        StatusCode::METHOD_NOT_ALLOWED,
        ask(Method::POST, "/_bruinet/test").of(&app).await.0
    );
    assert_eq!(
        StatusCode::METHOD_NOT_ALLOWED,
        ask(Method::POST, "/_bruinet").of(&app).await.0
    );
    // An address that only starts the same is the app's own.
    let (status, kind, _) = ask(Method::GET, "/_bruinetted").of(&app).await;
    assert_eq!((StatusCode::NOT_FOUND, ""), (status, kind.as_str()));
}

#[tokio::test]
async fn without_a_key_another_machine_is_refused() {
    let app = Bridge::new("axum", None).install(app());

    assert_eq!(
        StatusCode::FORBIDDEN,
        ask(Method::GET, "/_bruinet")
            .from("10.0.0.7:4000")
            .of(&app)
            .await
            .0
    );
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/_bruinet")
            .from("127.0.0.1:4000")
            .of(&app)
            .await
            .0
    );
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/_bruinet")
            .from("[::1]:4000")
            .of(&app)
            .await
            .0
    );
    // The app's own pages are not the bridge's to refuse.
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/").from("10.0.0.7:4000").of(&app).await.0
    );
}

#[tokio::test]
async fn without_a_key_an_app_that_does_not_say_who_asks_gets_no_answer() {
    let app = Bridge::new("axum", None).install(app());

    assert_eq!(
        StatusCode::FORBIDDEN,
        ask(Method::GET, "/_bruinet")
            .by_nobody_known()
            .of(&app)
            .await
            .0
    );
    let reset = ask(Method::POST, "/_bruinet/state/reset")
        .body(json!({"seed": "empty"}))
        .by_nobody_known();
    assert_eq!(StatusCode::FORBIDDEN, reset.of(&app).await.0);
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/").by_nobody_known().of(&app).await.0
    );

    let keyed = Bridge::new("axum", Some("k1".to_owned())).install(self::app());
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/_bruinet")
            .header("x-bruinet-key", "k1")
            .by_nobody_known()
            .of(&keyed)
            .await
            .0
    );
}

#[tokio::test]
async fn the_cookie_is_read_as_every_part_reads_it() {
    let app = Bridge::new("axum", None).install(app());

    for (line, name) in [
        ("bruinet-test=\"a b\"", json!("a b")),
        ("x[y]=1; bruinet-test=zz", json!("zz")),
        ("bruinet-test=", json!(null)),
        ("bruinet-test=\"\"", json!(null)),
        ("not-bruinet-test=x", json!(null)),
    ] {
        assert_eq!(
            json!({"test": name}),
            ask(Method::GET, "/_bruinet/test")
                .header("cookie", line)
                .json(&app)
                .await
                .1,
            "{line}"
        );
    }
}

#[tokio::test]
async fn a_path_is_recorded_as_it_was_sent() {
    let bridge = Bridge::new("axum", None);
    let app = bridge.clone().install(app());

    ask(Method::GET, "/a%20b/%C3%A9?x=1")
        .header("x-bruinet-test", "t1")
        .of(&app)
        .await;

    assert_eq!(
        vec![("GET".to_owned(), "/a%20b/%C3%A9".to_owned())],
        bridge.requests("t1")
    );
}

#[tokio::test]
async fn with_a_key_only_the_key_opens_it_from_anywhere() {
    let app = Bridge::new("axum", Some("k1".to_owned())).install(app());

    assert_eq!(
        StatusCode::UNAUTHORIZED,
        ask(Method::GET, "/_bruinet").of(&app).await.0
    );
    assert_eq!(
        StatusCode::UNAUTHORIZED,
        ask(Method::GET, "/_bruinet")
            .header("x-bruinet-key", "k2")
            .of(&app)
            .await
            .0
    );
    assert_eq!(
        StatusCode::UNAUTHORIZED,
        ask(Method::GET, "/_bruinet")
            .header("x-bruinet-key", "k")
            .of(&app)
            .await
            .0
    );
    let keyed = ask(Method::GET, "/_bruinet")
        .header("x-bruinet-key", "k1")
        .from("10.0.0.7:4000");
    assert_eq!(StatusCode::OK, keyed.of(&app).await.0);
}

#[test]
fn there_is_a_bridge_only_when_the_start_variable_is_exactly_1() {
    for off in [
        None,
        Some(""),
        Some("0"),
        Some("true"),
        Some("yes"),
        Some(" 1"),
        Some("11"),
    ] {
        assert!(
            Bridge::from_values("axum", off, Some("k1")).is_none(),
            "{off:?}"
        );
    }

    assert!(Bridge::from_values("axum", Some("1"), None).is_some());
}

#[tokio::test]
async fn an_empty_key_is_no_key_and_a_key_is_asked_for() {
    let open = Bridge::from_values("axum", Some("1"), Some(""))
        .unwrap()
        .install(app());
    assert_eq!(
        StatusCode::OK,
        ask(Method::GET, "/_bruinet").of(&open).await.0
    );

    let keyed = Bridge::from_values("axum", Some("1"), Some("k1"))
        .unwrap()
        .install(app());
    assert_eq!(
        StatusCode::UNAUTHORIZED,
        ask(Method::GET, "/_bruinet").of(&keyed).await.0
    );
}
