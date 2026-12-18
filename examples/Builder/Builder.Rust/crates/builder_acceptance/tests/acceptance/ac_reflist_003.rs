use builder::{Reference, ReferenceList};
use builder_acceptance::{Item, expect};
use builder_requirements::ids::AcReflist003;

#[test]
fn check() {
    let (a, b, c, d) = (
        Item::new("a"),
        Item::new("b"),
        Item::new("c"),
        Item::new("d"),
    );
    let mut list = ReferenceList::new();
    list.add_reference(&Reference::resolved_to(a.clone()));
    list.add(b.clone());
    list.insert(0, c.clone());
    expect!(
        AcReflist003,
        list.as_enumerable() == [c.clone(), a.clone(), b.clone()]
    );
    list.set(1, d.clone());
    expect!(
        AcReflist003,
        list.as_enumerable() == [c, d.clone(), b.clone()]
    );
    list.remove_at(0);
    expect!(
        AcReflist003,
        list.remove(&b) && !list.remove(&a) && list.as_enumerable() == [d]
    );
    list.clear();
    expect!(AcReflist003, list.count() == 0);
}
