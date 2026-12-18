//! Asynchronous object construction, with validation before construction and safe handling of circular object graphs.
//!
//! The `builder_derive` crate writes builders for structs: `#[derive(Builder)]`.

mod abstract_builder;
mod abstract_builder_state;
mod abstract_result_builder;
mod builder_attribute;
mod builder_list;
mod dictionary_builder;
mod failures_dictionary;
mod i_builder;
mod i_reference_builder;
mod i_reference_list;
mod i_result_builder;
mod list_builder;
mod member_name;
mod nested_dictionary_builder;
mod not_resolved_exception;
mod reference;
mod reference_list;
mod reference_not_resolved_exception;
mod validation_result;
mod visited_objects;

pub use abstract_builder::AbstractBuilder;
pub use abstract_builder_state::AbstractBuilderState;
pub use abstract_builder_state::BuilderId;
pub use abstract_result_builder::AbstractResultBuilder;
pub use builder_attribute::BuilderAttribute;
pub use builder_list::BuilderList;
pub use dictionary_builder::DictionaryBuilder;
pub use failures_dictionary::FailuresDictionary;
pub use i_builder::IBuilder;
pub use i_reference_builder::BuildFuture;
pub use i_reference_builder::IReferenceBuilder;
pub use i_reference_list::IReferenceList;
pub use i_result_builder::IResultBuilder;
pub use list_builder::ListBuilder;
pub use member_name::MemberName;
pub use nested_dictionary_builder::NestedDictionaryBuilder;
pub use not_resolved_exception::NotResolvedException;
pub use reference::Reference;
pub use reference_list::ReferenceList;
pub use reference_not_resolved_exception::ReferenceNotResolvedException;
pub use validation_result::BuildError;
pub use validation_result::ValidationResult;
pub use visited_objects::VisitedObjects;

/// The results that builds return.
pub use result;
/// The token that cancels a build.
pub use tokio_util::sync::CancellationToken;
