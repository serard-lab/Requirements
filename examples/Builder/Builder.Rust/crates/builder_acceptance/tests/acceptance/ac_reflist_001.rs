use builder::{Reference, ReferenceList, ReferenceNotResolvedException};
use builder_acceptance::{expect, panics_with_a};
use builder_requirements::ids::AcReflist001;

#[test]
fn check() {
    let list = ReferenceList::with_references([
        Reference::resolved_to("a".to_string()),
        Reference::unresolved(),
        Reference::resolved_to("b".to_string()),
    ]);
    expect!(AcReflist001, list.count() == 3 && !list.is_read_only());
    expect!(
        AcReflist001,
        list.as_enumerable() == ["a", "b"] && list.queryable() == ["a", "b"]
    );
    let mut enumerated = Vec::new();
    for item in &list {
        enumerated.push(item);
    }
    expect!(AcReflist001, enumerated == ["a", "b"]);
    let mut copy = vec![None; 4];
    list.copy_to(&mut copy, 1);
    expect!(
        AcReflist001,
        copy == [None, Some("a".to_string()), Some("b".to_string()), None]
    );
    expect!(
        AcReflist001,
        list.element_at(0) == "a" && list.get(2) == "b"
    );
    expect!(
        AcReflist001,
        panics_with_a::<ReferenceNotResolvedException>(|| {
            list.element_at(1);
        })
    );
    expect!(
        AcReflist001,
        panics_with_a::<ReferenceNotResolvedException>(|| {
            list.get(1);
        })
    );
    expect!(
        AcReflist001,
        ReferenceList::<String>::new().as_enumerable().is_empty()
    );
}
