use builder::IReferenceBuilder;
use builder_acceptance::{Member, TeamBuilder, expect, wait};
use builder_requirements::ids::AcGraph002;

#[test]
fn check() {
    let built = wait(TeamBuilder::new("Core", &["Ada", "Grace"]).build_async(None, None));
    let team = built.value_or_throw().resolved();
    let members = team.members();
    expect!(
        AcGraph002,
        team.name() == "Core" && members.iter().map(Member::name).eq(["Ada", "Grace"])
    );
    expect!(
        AcGraph002,
        members
            .iter()
            .all(|member| member.team().as_ref() == Some(&team))
    );
}
