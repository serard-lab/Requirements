use builder::{MemberName, VisitedObjects};
use builder_acceptance::{Item, ProbeBuilder, expect};
use builder_requirements::ids::AcGraph003;

#[test]
fn check() {
    let visited = VisitedObjects::new();
    let builder = ProbeBuilder::new();
    expect!(
        AcGraph003,
        !visited.is_visited::<MemberName>(None, &builder)
            && !visited.is_visited::<MemberName>(None, &builder)
    );
    let first = MemberName::of::<Item>("Name");
    let equal = MemberName::of::<Item>("Name");
    expect!(AcGraph003, first == equal);
    expect!(
        AcGraph003,
        !visited.is_visited(Some(&first), &builder) && visited.is_visited(Some(&first), &builder)
    );
    expect!(
        AcGraph003,
        !visited.is_visited(Some(&equal), &builder) && visited.is_visited(Some(&equal), &builder)
    );
}
