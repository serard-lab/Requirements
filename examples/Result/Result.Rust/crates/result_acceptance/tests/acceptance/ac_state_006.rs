use result::{ValidatedResult, ValidationError};
use result_acceptance::expect;
use result_requirements::ids::AcState006;

#[test]
fn check() {
    let success = ValidatedResult::success("hello".to_string());
    let failure = ValidatedResult::<String>::failure(ValidationError::new("err", ["Field"]));
    // 50 threads read 10 times each: 500 reads, as the specification's 500 tasks.
    let reads: Vec<(String, usize, i32)> = std::thread::scope(|scope| {
        let threads: Vec<_> = (0..50)
            .map(|_| {
                scope.spawn(|| {
                    (0..10)
                        .map(|_| {
                            (
                                success.value_or_throw(),
                                failure.validation_results().len(),
                                success.r#match(|_| 1, |_| 2),
                            )
                        })
                        .collect::<Vec<_>>()
                })
            })
            .collect();
        threads
            .into_iter()
            .flat_map(|thread| thread.join().expect(AcState006::FAILURE))
            .collect()
    });
    expect!(AcState006, reads.len() == 500);
    expect!(
        AcState006,
        reads
            .iter()
            .all(|read| *read == ("hello".to_string(), 1, 1))
    );
}
