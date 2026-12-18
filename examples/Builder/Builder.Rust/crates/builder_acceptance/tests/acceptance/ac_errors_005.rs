use builder::{MemberName, ValidationResult};
use builder_acceptance::{Item, expect, messages, same};
use builder_requirements::ids::AcErrors005;

#[test]
fn check() {
    let validation = ValidationResult::new();
    std::thread::scope(|scope| {
        for member in 0..8 {
            for error in 0..50 {
                let validation = &validation;
                scope.spawn(move || {
                    validation.add_error(
                        &MemberName::of::<Item>(format!("M{member}")),
                        format!("{member}-{error}"),
                    );
                });
            }
        }
    });
    let merged = validation.to_validation_error();
    let expected: Vec<String> = (0..8)
        .flat_map(|member| (0..50).map(move |error| format!("{member}-{error}")))
        .collect();
    expect!(AcErrors005, same(&messages(&merged), &expected));
    let item = std::any::type_name::<Item>();
    let members: Vec<String> = (0..8).map(|member| format!("{item}.M{member}")).collect();
    expect!(AcErrors005, same(&merged.member_names, &members));
}
