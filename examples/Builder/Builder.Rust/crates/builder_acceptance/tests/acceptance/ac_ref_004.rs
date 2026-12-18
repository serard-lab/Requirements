use builder::Reference;
use builder_acceptance::{expect, thrown};
use builder_requirements::ids::AcRef004;

#[test]
fn check() {
    for _ in 0..20 {
        let reference = Reference::<String>::new();
        let winners: Vec<String> = std::thread::scope(|scope| {
            let threads: Vec<_> = (0..32)
                .map(|index| {
                    let reference = &reference;
                    scope.spawn(move || {
                        let value = format!("value-{index}");
                        thrown(|| {
                            reference.resolve(value.clone());
                        })
                        .is_none()
                        .then_some(value)
                    })
                })
                .collect();
            threads
                .into_iter()
                .filter_map(|thread| thread.join().expect("a thread"))
                .collect()
        });
        expect!(
            AcRef004,
            winners.len() == 1 && reference.resolved() == winners[0]
        );
    }
}
