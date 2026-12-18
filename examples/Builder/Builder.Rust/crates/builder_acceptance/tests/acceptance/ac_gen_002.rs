use std::collections::HashMap;

use builder::IReferenceBuilder;
use builder_acceptance::targets::ProductBuilder;
use builder_acceptance::{expect, wait};
use builder_requirements::ids::AcGen002;

#[test]
fn check() {
    let product = wait(
        ProductBuilder::new()
            .with_tag("new")
            .with_tag("sale")
            .with_score("math", 1)
            .with_score("art", 2)
            .with_score("math", 3)
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(
        AcGen002,
        product.tags == Some(vec!["new".to_string(), "sale".to_string()])
    );
    let scores = product.scores.expect("scores");
    expect!(
        AcGen002,
        scores.len() == 2 && scores["math"] == 3 && scores["art"] == 2
    );

    // The object gets copies of what the builder was given, which keeps its own: C#'s identity becomes equality.
    let tags = vec!["kept".to_string()];
    let scores = HashMap::from([("kept".to_string(), 1)]);
    let given = wait(
        ProductBuilder::new()
            .with_tags(tags.clone())
            .with_scores(scores.clone())
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(
        AcGen002,
        given.tags == Some(tags) && given.scores == Some(scores)
    );
    let configured = wait(
        ProductBuilder::new()
            .with_scores_configured(|entries| {
                entries.with("x".to_string(), 9);
            })
            .build_async(None, None),
    )
    .value_or_throw()
    .resolved();
    expect!(
        AcGen002,
        configured.scores == Some(HashMap::from([("x".to_string(), 9)]))
    );
}
