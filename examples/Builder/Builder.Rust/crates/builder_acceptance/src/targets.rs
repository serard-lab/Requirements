//! The structs that derive builders, as the specification's targets. Their fields are options, because a builder may
//! leave any of them unset.

use std::collections::HashMap;

use builder::result::TypedResult;
use builder::{BuildError, CancellationToken};
use builder_derive::Builder;

use crate::InvalidOperation;

/// Made with a struct expression, the default.
#[derive(Debug, Clone, Default, PartialEq, Eq, Builder)]
pub struct Product {
    pub name: Option<String>,
    pub price: Option<i32>,
    pub tags: Option<Vec<String>>,
    pub scores: Option<HashMap<String, i32>>,
}

/// An item of an order, which has a builder of its own.
#[derive(Debug, Clone, Default, PartialEq, Eq, Builder)]
pub struct OrderLine {
    pub sku: Option<String>,
    pub quantity: Option<i32>,
}

/// Collections of a struct that derives a builder: the order's builder builds their items.
#[derive(Debug, Clone, Default, PartialEq, Eq, Builder)]
pub struct Order {
    #[builder(nested)]
    pub lines: Option<Vec<OrderLine>>,
    #[builder(nested)]
    pub extras: Option<HashMap<String, OrderLine>>,
}

/// Made with its constructor, which takes the properties in their order.
#[derive(Debug, Clone, PartialEq, Eq, Builder)]
#[builder(instantiation = "ctor")]
pub struct Point {
    pub x: Option<i32>,
    pub y: Option<i32>,
    made_by_constructor: bool,
}

impl Point {
    pub fn new(x: Option<i32>, y: Option<i32>) -> Self {
        Self {
            x,
            y,
            made_by_constructor: true,
        }
    }

    pub fn made_by_constructor(&self) -> bool {
        self.made_by_constructor
    }
}

/// Made with its factory, which takes the properties in their order. Rust has no decimal: the amount is a float.
#[derive(Debug, Clone, PartialEq, Builder)]
#[builder(instantiation = "factory:of")]
pub struct Money {
    pub amount: Option<f64>,
    pub currency: Option<String>,
    made_by_factory: bool,
}

impl Money {
    pub fn of(amount: Option<f64>, currency: Option<String>) -> Self {
        Self {
            amount,
            currency,
            made_by_factory: true,
        }
    }

    pub fn made_by_factory(&self) -> bool {
        self.made_by_factory
    }
}

/// Made by the hooks of its builder: `LabelBuilder` has no `new`, as C#'s is abstract.
#[derive(Debug, Clone, Default, PartialEq, Eq, Builder)]
#[builder(instantiation = "custom")]
pub struct Label {
    pub text: Option<String>,
}

/// The hooks that make a label with its text in capitals.
#[derive(Debug, Default)]
pub struct Upper;

impl LabelBuilderHooks for Upper {
    fn create_instance(&self, builder: &LabelBuilder<Self>) -> Label {
        Label {
            text: builder.text().map(|text| text.to_uppercase()),
        }
    }
}

pub type UpperLabelBuilder = LabelBuilder<Upper>;

/// Built in typed builds: a failure is an `InvalidOperation`.
#[derive(Debug, Clone, Default, PartialEq, Eq, Builder)]
#[builder(exception = InvalidOperation)]
pub struct Account {
    pub owner: Option<String>,
}

/// The hooks that require an owner. The derive leaves the typed instantiation to them.
#[derive(Debug, Default)]
pub struct StrictAccount;

impl AccountBuilderHooks for StrictAccount {
    fn validate_owner(&self, value: Option<&String>) -> Option<Vec<BuildError>> {
        value.is_none().then(|| vec!["Owner is required.".into()])
    }

    async fn instantiate_async(
        &self,
        builder: &AccountBuilder<Self>,
        _cancellation_token: Option<&CancellationToken>,
    ) -> TypedResult<Account, InvalidOperation> {
        TypedResult::success(builder.create_instance())
    }
}

pub type StrictAccountBuilder = AccountBuilder<StrictAccount>;

/// The hooks that reject a missing name, a negative price and empty tags.
#[derive(Debug, Default)]
pub struct StrictProduct;

impl ProductBuilderHooks for StrictProduct {
    fn validate_name(&self, value: Option<&String>) -> Option<Vec<BuildError>> {
        value.is_none().then(|| vec!["Name is required.".into()])
    }

    fn validate_price(&self, value: Option<&i32>) -> Option<Vec<BuildError>> {
        value
            .is_some_and(|price| *price < 0)
            .then(|| vec!["Price is negative.".into(), "Prices start at 0.".into()])
    }

    fn validate_tags_item(&self, item: &String, index: usize) -> Option<Vec<BuildError>> {
        item.is_empty()
            .then(|| vec![format!("Tag {index} is empty.").into()])
    }
}

pub type StrictProductBuilder = ProductBuilder<StrictProduct>;
