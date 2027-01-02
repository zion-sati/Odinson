// The Rust side of compare-with-rust.sh: serde_json and sonic-rs, into types that own their text, as the C# types do, and into
// types that borrow it from the file where they can.
use serde::{Deserialize, Serialize};
use std::{
    borrow::Cow,
    collections::BTreeMap as Map,
    hint::black_box,
    time::{Duration, Instant},
};

#[global_allocator]
static ALLOCATOR: mimalloc::MiMalloc = mimalloc::MiMalloc;

pub mod owned {
    use super::*;
    #[derive(Deserialize, Serialize)]
    pub struct Tweets {
        pub statuses: Vec<Tweet>,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Tweet {
        pub created_at: String,
        pub id: u64,
        pub text: String,
        pub user: User,
        pub retweet_count: u64,
        pub favorite_count: u64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct User {
        pub id: u64,
        pub name: String,
        pub screen_name: String,
        pub location: String,
        pub description: String,
        pub verified: bool,
        pub followers_count: u64,
        pub friends_count: u64,
        pub statuses_count: u64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Products {
        pub items: Vec<Product>,
        pub count: i32,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Product {
        pub id: i32,
        pub name: String,
        pub category: String,
        pub price: i32,
        pub quantity: i32,
        pub active: bool,
        pub tags: Vec<String>,
        pub rating: Rating,
        pub total: i64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Event {
        #[serde(rename = "type")]
        pub kind: String,
        pub created_at: String,
        pub actor: Account,
        pub repo: Repository,
        pub public: bool,
        pub org: Option<Account>,
        pub id: String,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Account {
        pub gravatar_id: String,
        pub login: String,
        pub avatar_url: String,
        pub url: String,
        pub id: u32,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Repository {
        pub url: String,
        pub id: u32,
        pub name: String,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Catalog {
        pub area_names: Map<u32, String>,
        pub audience_sub_category_names: Map<u32, String>,
        pub block_names: Map<u32, String>,
        pub events: Map<u32, Concert>,
        pub performances: Vec<Performance>,
        pub seat_category_names: Map<u32, String>,
        pub sub_topic_names: Map<u32, String>,
        pub subject_names: Map<u32, String>,
        pub topic_names: Map<u32, String>,
        pub topic_sub_topics: Map<u32, Vec<u32>>,
        pub venue_names: Map<String, String>,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Concert {
        pub description: (),
        pub id: u32,
        pub logo: Option<String>,
        pub name: String,
        pub sub_topic_ids: Vec<u32>,
        pub subject_code: (),
        pub subtitle: (),
        pub topic_ids: Vec<u32>,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Performance {
        pub event_id: u32,
        pub id: u32,
        pub logo: Option<String>,
        pub name: (),
        pub prices: Vec<Price>,
        pub seat_categories: Vec<SeatCategory>,
        pub seat_map_image: (),
        pub start: u64,
        pub venue_code: String,
    }
}
pub mod borrowed {
    use super::*;
    #[derive(Deserialize, Serialize)]
    pub struct Tweets<'a> {
        #[serde(borrow)]
        pub statuses: Vec<Tweet<'a>>,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Tweet<'a> {
        #[serde(borrow)]
        pub created_at: Cow<'a, str>,
        pub id: u64,
        #[serde(borrow)]
        pub text: Cow<'a, str>,
        #[serde(borrow)]
        pub user: User<'a>,
        pub retweet_count: u64,
        pub favorite_count: u64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct User<'a> {
        pub id: u64,
        #[serde(borrow)]
        pub name: Cow<'a, str>,
        #[serde(borrow)]
        pub screen_name: Cow<'a, str>,
        #[serde(borrow)]
        pub location: Cow<'a, str>,
        #[serde(borrow)]
        pub description: Cow<'a, str>,
        pub verified: bool,
        pub followers_count: u64,
        pub friends_count: u64,
        pub statuses_count: u64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Products<'a> {
        #[serde(borrow)]
        pub items: Vec<Product<'a>>,
        pub count: i32,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Product<'a> {
        pub id: i32,
        #[serde(borrow)]
        pub name: Cow<'a, str>,
        #[serde(borrow)]
        pub category: Cow<'a, str>,
        pub price: i32,
        pub quantity: i32,
        pub active: bool,
        #[serde(borrow)]
        pub tags: Vec<&'a str>,
        pub rating: Rating,
        pub total: i64,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Event<'a> {
        #[serde(rename = "type")]
        #[serde(borrow)]
        pub kind: Cow<'a, str>,
        #[serde(borrow)]
        pub created_at: Cow<'a, str>,
        #[serde(borrow)]
        pub actor: Account<'a>,
        #[serde(borrow)]
        pub repo: Repository<'a>,
        pub public: bool,
        #[serde(borrow)]
        pub org: Option<Account<'a>>,
        #[serde(borrow)]
        pub id: Cow<'a, str>,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Account<'a> {
        #[serde(borrow)]
        pub gravatar_id: Cow<'a, str>,
        #[serde(borrow)]
        pub login: Cow<'a, str>,
        #[serde(borrow)]
        pub avatar_url: Cow<'a, str>,
        #[serde(borrow)]
        pub url: Cow<'a, str>,
        pub id: u32,
    }
    #[derive(Deserialize, Serialize)]
    pub struct Repository<'a> {
        #[serde(borrow)]
        pub url: Cow<'a, str>,
        pub id: u32,
        #[serde(borrow)]
        pub name: Cow<'a, str>,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Catalog<'a> {
        #[serde(borrow)]
        pub area_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub audience_sub_category_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub block_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub events: Map<u32, Concert<'a>>,
        #[serde(borrow)]
        pub performances: Vec<Performance<'a>>,
        #[serde(borrow)]
        pub seat_category_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub sub_topic_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub subject_names: Map<u32, Cow<'a, str>>,
        #[serde(borrow)]
        pub topic_names: Map<u32, Cow<'a, str>>,
        pub topic_sub_topics: Map<u32, Vec<u32>>,
        #[serde(borrow)]
        pub venue_names: Map<Cow<'a, str>, Cow<'a, str>>,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Concert<'a> {
        pub description: (),
        pub id: u32,
        #[serde(borrow)]
        pub logo: Option<Cow<'a, str>>,
        #[serde(borrow)]
        pub name: Cow<'a, str>,
        pub sub_topic_ids: Vec<u32>,
        pub subject_code: (),
        pub subtitle: (),
        pub topic_ids: Vec<u32>,
    }
    #[derive(Deserialize, Serialize)]
    #[serde(rename_all = "camelCase")]
    pub struct Performance<'a> {
        pub event_id: u32,
        pub id: u32,
        #[serde(borrow)]
        pub logo: Option<Cow<'a, str>>,
        pub name: (),
        pub prices: Vec<Price>,
        pub seat_categories: Vec<SeatCategory>,
        pub seat_map_image: (),
        pub start: u64,
        #[serde(borrow)]
        pub venue_code: Cow<'a, str>,
    }
}
#[derive(Deserialize, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Price {
    pub amount: u32,
    pub audience_sub_category_id: u32,
    pub seat_category_id: u32,
}
#[derive(Deserialize, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct SeatCategory {
    pub areas: Vec<Area>,
    pub seat_category_id: u32,
}
#[derive(Deserialize, Serialize)]
#[serde(rename_all = "camelCase")]
pub struct Area {
    pub area_id: u32,
    pub block_ids: Vec<u32>,
}
#[derive(Deserialize, Serialize, Clone, Copy)]
pub struct Rating {
    pub score: i32,
    pub count: i32,
}

macro_rules! sums {
    ($t:expr, tweets) => {
        $t.statuses
            .iter()
            .map(|t| {
                let u = &t.user;
                t.id.wrapping_add(
                    t.retweet_count + t.favorite_count + (t.created_at.len() + t.text.len()) as u64,
                )
                .wrapping_add(
                    u.id + u.followers_count
                        + u.friends_count
                        + u.statuses_count
                        + u.verified as u64,
                )
                .wrapping_add(
                    (u.name.len() + u.screen_name.len() + u.location.len() + u.description.len())
                        as u64,
                )
            })
            .fold(0u64, |a, b| a.wrapping_add(b))
    };
    ($t:expr, products) => {
        $t.items
            .iter()
            .map(|i| {
                (i.id as i64
                    + i.price as i64
                    + i.quantity as i64
                    + i.total
                    + i.rating.score as i64
                    + i.rating.count as i64) as u64
                    + i.active as u64
                    + (i.name.len()
                        + i.category.len()
                        + i.tags.iter().map(|t| t.len()).sum::<usize>()) as u64
            })
            .sum::<u64>()
            + $t.count as u64
    };
    ($t:expr, events) => {{
        macro_rules! acc {
            ($a:expr) => {
                ($a.gravatar_id.len() + $a.login.len() + $a.avatar_url.len() + $a.url.len()) as u64
                    + $a.id as u64
            };
        }
        $t.iter()
            .map(|e| {
                (e.kind.len()
                    + e.created_at.len()
                    + e.id.len()
                    + e.repo.url.len()
                    + e.repo.name.len()) as u64
                    + e.public as u64
                    + e.repo.id as u64
                    + acc!(e.actor)
                    + e.org.as_ref().map_or(0, |o| acc!(o))
            })
            .sum::<u64>()
    }};
    ($t:expr, catalog) => {{
        macro_rules! names {
            ($n:expr) => {
                $n.iter()
                    .map(|(k, v)| *k as u64 + v.len() as u64)
                    .sum::<u64>()
            };
        }
        let ids = |v: &Vec<u32>| v.iter().map(|x| *x as u64).sum::<u64>();
        names!($t.area_names)
            + names!($t.audience_sub_category_names)
            + names!($t.block_names)
            + names!($t.seat_category_names)
            + names!($t.sub_topic_names)
            + names!($t.subject_names)
            + names!($t.topic_names)
            + $t.venue_names
                .iter()
                .map(|(k, v)| (k.len() + v.len()) as u64)
                .sum::<u64>()
            + $t.topic_sub_topics
                .iter()
                .map(|(k, v)| *k as u64 + ids(v))
                .sum::<u64>()
            + $t.events
                .iter()
                .map(|(k, e)| {
                    *k as u64
                        + e.id as u64
                        + (e.logo.as_ref().map_or(0, |l| l.len()) + e.name.len()) as u64
                        + ids(&e.sub_topic_ids)
                        + ids(&e.topic_ids)
                })
                .sum::<u64>()
            + $t.performances
                .iter()
                .map(|p| {
                    p.event_id as u64
                        + p.id as u64
                        + (p.logo.as_ref().map_or(0, |l| l.len()) + p.venue_code.len()) as u64
                        + p.start
                        + p.prices
                            .iter()
                            .map(|x| {
                                x.amount as u64
                                    + x.audience_sub_category_id as u64
                                    + x.seat_category_id as u64
                            })
                            .sum::<u64>()
                        + p.seat_categories
                            .iter()
                            .map(|c| {
                                c.seat_category_id as u64
                                    + c.areas
                                        .iter()
                                        .map(|a| a.area_id as u64 + ids(&a.block_ids))
                                        .sum::<u64>()
                            })
                            .sum::<u64>()
                })
                .sum::<u64>()
    }};
}

fn measure(name: String, runs: u64, sum: u64, bytes: usize, mut run: impl FnMut()) {
    for _ in 0..runs {
        run()
    }
    let (begin, mut total) = (Instant::now(), 0);
    while begin.elapsed() < Duration::from_secs(2) {
        for _ in 0..runs {
            run()
        }
        total += runs;
    }
    println!(
        "{name} {:.2} us, {bytes} bytes, sum {sum}",
        begin.elapsed().as_secs_f64() * 1e6 / total as f64
    );
}

macro_rules! race {
    ($lib:ident, $ty:ty, $borrowed:ty, $kind:tt, $file:expr, $runs:expr, $json:expr) => {{
        let lib = stringify!($lib);
        let value: $ty = $lib::from_slice($json).unwrap();
        measure(
            format!("{lib} {} read", $file),
            $runs,
            sums!(value, $kind),
            $json.len(),
            || {
                black_box($lib::from_slice::<$ty>(black_box($json)).unwrap());
            },
        );
        let b: $borrowed = $lib::from_slice($json).unwrap();
        measure(
            format!("{lib}-borrowed {} read", $file),
            $runs,
            sums!(b, $kind),
            $json.len(),
            || {
                black_box($lib::from_slice::<$borrowed>(black_box($json)).unwrap());
            },
        );
        let written = $lib::to_vec(&value).unwrap();
        let again: $ty = $lib::from_slice(&written).unwrap();
        measure(
            format!("{lib} {} write", $file),
            $runs,
            sums!(again, $kind),
            written.len(),
            || {
                black_box($lib::to_vec(black_box(&value)).unwrap());
            },
        );
    }};
}

fn main() {
    let a: Vec<String> = std::env::args().collect();
    let json = &std::fs::read(&a[3]).unwrap()[..];
    macro_rules! with {
        ($lib:ident) => {
            match &a[2][..] {
                "twitter" => race!(
                    $lib,
                    owned::Tweets,
                    borrowed::Tweets,
                    tweets,
                    "twitter",
                    20,
                    json
                ),
                "products" => race!(
                    $lib,
                    owned::Products,
                    borrowed::Products,
                    products,
                    "products",
                    1000,
                    json
                ),
                "citm_catalog" => race!(
                    $lib,
                    owned::Catalog,
                    borrowed::Catalog,
                    catalog,
                    "citm_catalog",
                    20,
                    json
                ),
                _ => race!(
                    $lib,
                    Vec<owned::Event>,
                    Vec<borrowed::Event>,
                    events,
                    "github_events",
                    200,
                    json
                ),
            }
        };
    }
    if a[1] == "serde_json" {
        with!(serde_json)
    } else {
        with!(sonic_rs)
    }
}
