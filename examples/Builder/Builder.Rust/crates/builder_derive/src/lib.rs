//! Writes a builder for a struct: `#[derive(Builder)]`. It is the Rust form of the C# source generator of the builder
//! library: the generator reads the classes marked `[Builder]`, and the derive reads the structs that derive it.
//!
//! For `struct Product`, it writes `ProductBuilder<THooks = ()>`, an `AbstractBuilder` of products, and the trait
//! `ProductBuilderHooks`. Each public field of the struct is a property of the builder:
//!
//! - `with_name(value)` sets it, and `name()` reads it.
//! - The hooks' `validate_name(value)` returns its errors; the default returns none. A list adds
//!   `validate_tags_item(item, index)`.
//! - A list `tags: Vec<T>` adds `with_tag(item)`. A map `scores: HashMap<K, V>` adds `with_score(key, value)` and
//!   `with_scores_configured(|entries| ...)`, which configures a `DictionaryBuilder`.
//! - `#[builder(nested)]` on a list or a map says that its items have a builder of their own, named after their type:
//!   `OrderLineBuilder` for `OrderLine`. The list adds `with_line(item)`, `with_line_configured(|line| ...)` and
//!   `with_lines_configured(|lines| ...)`; the map adds `with_extra(key, |line| ...)` and
//!   `with_extras_configured(|extras| ...)`. The builder builds the items when it builds the object.
//!
//! The hooks stand for C#'s subclasses of the generated builder: `type StrictProductBuilder =
//! ProductBuilder<Strict>`, where `Strict` implements `ProductBuilderHooks`. `()` is the hooks that change nothing.
//!
//! `#[builder(...)]` on the struct chooses how the builder makes the object, as C#'s `[Builder]` does:
//!
//! - `instantiation = "init"`, the default: a struct expression, with `..Default::default()` for the other fields.
//! - `instantiation = "ctor"`: `Product::new(name, price, ...)`, with the properties in their order.
//! - `instantiation = "factory:of"`: `Product::of(name, price, ...)`.
//! - `instantiation = "custom"`: the hooks' `create_instance(builder)`, which they must write.
//! - `exception = InvalidOperation`: the builder is also an `AbstractResultBuilder<InvalidOperation>`, whose failures
//!   are that error, made `From<String>` the message. The hooks write `instantiate_async(builder, token)`.

use proc_macro::TokenStream;
use proc_macro2::TokenStream as Tokens;
use quote::{format_ident, quote};
use syn::spanned::Spanned;
use syn::{
    Data, DeriveInput, Error, Fields, GenericArgument, Ident, LitStr, Path, PathArguments, Type,
    TypePath, Visibility, parse_macro_input,
};

/// Writes the builder of a struct. See the crate's documentation.
#[proc_macro_derive(Builder, attributes(builder))]
pub fn derive_builder(input: TokenStream) -> TokenStream {
    let input = parse_macro_input!(input as DeriveInput);
    match Target::read(&input) {
        Ok(target) => target.emit().into(),
        Err(error) => error.to_compile_error().into(),
    }
}

/// How the builder makes the object.
enum Instantiation {
    Init,
    Ctor,
    Factory(Ident),
    Custom,
}

/// What a property holds.
enum Kind {
    Value,
    List { item: Box<Type> },
    Map { key: Box<Type>, value: Box<Type> },
}

/// A public field of the struct.
struct Property {
    field: Ident,
    /// The type of the field, without the `Option` around it.
    value: Type,
    optional: bool,
    kind: Kind,
    /// The builder of the items, for `#[builder(nested)]`.
    item_builder: Option<Type>,
}

/// A struct that derives `Builder`.
struct Target {
    name: Ident,
    visibility: Visibility,
    instantiation: Instantiation,
    exception: Option<Path>,
    properties: Vec<Property>,
    /// Whether the struct has fields that are not properties, which a struct expression leaves to `Default`.
    other_fields: bool,
}

impl Target {
    fn read(input: &DeriveInput) -> syn::Result<Self> {
        if !input.generics.params.is_empty() {
            return Err(Error::new(
                input.generics.span(),
                "#[derive(Builder)] takes structs without generics",
            ));
        }
        let Data::Struct(data) = &input.data else {
            return Err(Error::new(input.span(), "#[derive(Builder)] takes structs"));
        };
        let Fields::Named(fields) = &data.fields else {
            return Err(Error::new(
                input.span(),
                "#[derive(Builder)] takes structs with named fields",
            ));
        };
        let mut instantiation = Instantiation::Init;
        let mut exception = None;
        for attribute in input
            .attrs
            .iter()
            .filter(|attribute| attribute.path().is_ident("builder"))
        {
            attribute.parse_nested_meta(|meta| {
                if meta.path.is_ident("instantiation") {
                    let text: LitStr = meta.value()?.parse()?;
                    instantiation = Self::instantiation(&text)?;
                    Ok(())
                } else if meta.path.is_ident("exception") {
                    exception = Some(meta.value()?.parse()?);
                    Ok(())
                } else {
                    Err(meta.error("#[builder] on a struct takes instantiation and exception"))
                }
            })?;
        }
        let mut properties = Vec::new();
        let mut other_fields = false;
        for field in &fields.named {
            let name = field.ident.clone().expect("a named field");
            if !matches!(field.vis, Visibility::Public(_)) {
                other_fields = true;
                continue;
            }
            let mut nested = false;
            for attribute in field
                .attrs
                .iter()
                .filter(|attribute| attribute.path().is_ident("builder"))
            {
                attribute.parse_nested_meta(|meta| {
                    if meta.path.is_ident("nested") {
                        nested = true;
                        Ok(())
                    } else {
                        Err(meta.error("#[builder] on a field takes nested"))
                    }
                })?;
            }
            properties.push(Property::read(name, &field.ty, nested)?);
        }
        Ok(Self {
            name: input.ident.clone(),
            visibility: input.vis.clone(),
            instantiation,
            exception,
            properties,
            other_fields,
        })
    }

    fn instantiation(text: &LitStr) -> syn::Result<Instantiation> {
        let value = text.value();
        match value.as_str() {
            "" | "init" => Ok(Instantiation::Init),
            "ctor" => Ok(Instantiation::Ctor),
            "custom" => Ok(Instantiation::Custom),
            _ => match value.strip_prefix("factory:") {
                Some(factory) if !factory.is_empty() => {
                    Ok(Instantiation::Factory(Ident::new(factory, text.span())))
                }
                _ => Err(Error::new(
                    text.span(),
                    "instantiation is \"init\", \"ctor\", \"factory:<name>\" or \"custom\"",
                )),
            },
        }
    }

    /// Whether `()` can be the hooks: the builder needs nothing from the developer.
    fn has_default_hooks(&self) -> bool {
        !matches!(self.instantiation, Instantiation::Custom) && self.exception.is_none()
    }

    fn emit(&self) -> Tokens {
        let target = &self.name;
        let visibility = &self.visibility;
        let builder = format_ident!("{}Builder", target);
        let hooks = format_ident!("{}BuilderHooks", target);
        let type_name = format!("::{builder}");
        let fields = self.properties.iter().map(Property::fields);
        let starts = self.properties.iter().map(Property::start);
        let getters = self.properties.iter().map(Property::getter);
        let setters = self.properties.iter().map(Property::setters);
        let hook_methods = self.properties.iter().map(Property::hooks);
        let validations = self.properties.iter().map(Property::validation);
        let deferred = self.properties.iter().map(Property::deferred_build);
        let create_instance = self.create_instance();

        let (hooks_default, default_parameter, new) = if self.has_default_hooks() {
            (
                quote! {
                    impl #hooks for () {}
                },
                quote! { = () },
                quote! {
                    impl #builder {
                        /// A builder with the hooks that change nothing.
                        pub fn new() -> Self {
                            Self::with_hooks(())
                        }
                    }
                },
            )
        } else {
            (Tokens::new(), Tokens::new(), Tokens::new())
        };
        let custom_hook = matches!(self.instantiation, Instantiation::Custom).then(|| {
            quote! {
                /// Makes the object from what the builder was given.
                fn create_instance(&self, builder: &#builder<Self>) -> #target;
            }
        });
        let (typed_hook, typed_impl, build_exception) = self.typed(target, &builder, &hooks);

        quote! {
            #[doc = concat!("The hooks of a [`", stringify!(#builder), "`], as the overrides of a C# subclass: each has a default but the ones that make the object.")]
            #[allow(async_fn_in_trait)]
            #visibility trait #hooks: Sized {
                #(#hook_methods)*
                #custom_hook
                #typed_hook
            }

            #hooks_default

            #[doc = concat!("The builder of [`", stringify!(#target), "`], which `#[derive(Builder)]` wrote.")]
            #visibility struct #builder<THooks #default_parameter> {
                builder_hooks: THooks,
                builder_state: ::builder::AbstractBuilderState<#target>,
                #(#fields)*
            }

            #new

            impl<THooks: #hooks> #builder<THooks> {
                /// The full name of the builder, which names the members of its validation errors.
                pub const TYPE_NAME: &'static str = concat!(module_path!(), #type_name);

                /// A builder with the given hooks.
                pub fn with_hooks(hooks: THooks) -> Self {
                    Self {
                        builder_hooks: hooks,
                        builder_state: ::builder::AbstractBuilderState::new(),
                        #(#starts)*
                    }
                }

                #(#getters)*
                #(#setters)*

                /// Makes the object from what the builder was given.
                pub fn create_instance(&self) -> #target {
                    #create_instance
                }

                fn failure_message(
                    validation_result: &::builder::result::ValidatedResult<::builder::ValidationResult>,
                ) -> String {
                    validation_result
                        .value_or_throw()
                        .to_validation_error()
                        .error_message
                        .unwrap_or_default()
                }
            }

            impl<THooks: #hooks + ::std::default::Default> ::std::default::Default for #builder<THooks> {
                fn default() -> Self {
                    Self::with_hooks(THooks::default())
                }
            }

            impl<THooks: #hooks> ::builder::AbstractBuilder for #builder<THooks> {
                type Class = #target;

                fn abstract_builder_state(&self) -> &::builder::AbstractBuilderState<#target> {
                    &self.builder_state
                }

                fn build_exception(
                    &self,
                    validation_result: &::builder::result::ValidatedResult<::builder::ValidationResult>,
                ) -> ::builder::BuildError {
                    #build_exception
                }

                async fn instantiate(
                    &self,
                    reference: &::builder::Reference<#target>,
                    visited_objects: &::builder::VisitedObjects,
                    cancellation_token: ::std::option::Option<&::builder::CancellationToken>,
                ) -> ::builder::result::ValidatedResult<::builder::Reference<#target>> {
                    let _ = (visited_objects, cancellation_token);
                    #(#deferred)*
                    ::builder::result::ValidatedResult::success(reference.resolve(self.create_instance()))
                }

                async fn validate_async(
                    &self,
                    cancellation_token: ::std::option::Option<&::builder::CancellationToken>,
                ) -> ::builder::result::ValidatedResult<::builder::ValidationResult> {
                    let _ = cancellation_token;
                    let validation = ::builder::ValidationResult::new();
                    #(#validations)*
                    ::builder::result::ValidatedResult::success(validation)
                }
            }

            #typed_impl
        }
    }

    /// The hook, the trait and the error of a typed build, when the struct names an exception.
    fn typed(&self, target: &Ident, builder: &Ident, hooks: &Ident) -> (Tokens, Tokens, Tokens) {
        let Some(exception) = &self.exception else {
            return (
                Tokens::new(),
                Tokens::new(),
                quote! { ::std::convert::From::from(Self::failure_message(validation_result)) },
            );
        };
        (
            quote! {
                /// Makes the object of a typed build, which C#'s generator leaves to the developer too.
                async fn instantiate_async(
                    &self,
                    builder: &#builder<Self>,
                    cancellation_token: ::std::option::Option<&::builder::CancellationToken>,
                ) -> ::builder::result::TypedResult<#target, #exception>;
            },
            quote! {
                impl<THooks: #hooks> ::builder::AbstractResultBuilder<#exception> for #builder<THooks> {
                    fn typed_build_exception(
                        &self,
                        validation_result: &::builder::result::ValidatedResult<::builder::ValidationResult>,
                    ) -> #exception {
                        <#exception as ::std::convert::From<String>>::from(Self::failure_message(validation_result))
                    }

                    async fn instantiate_async(
                        &self,
                        cancellation_token: ::std::option::Option<&::builder::CancellationToken>,
                    ) -> ::builder::result::TypedResult<#target, #exception> {
                        self.builder_hooks.instantiate_async(self, cancellation_token).await
                    }
                }
            },
            quote! {
                ::std::boxed::Box::new(
                    <Self as ::builder::AbstractResultBuilder<#exception>>::typed_build_exception(self, validation_result),
                )
            },
        )
    }

    fn create_instance(&self) -> Tokens {
        let target = &self.name;
        let values = self.properties.iter().map(Property::instance_value);
        match &self.instantiation {
            Instantiation::Init => {
                let names = self.properties.iter().map(|property| &property.field);
                let rest = self
                    .other_fields
                    .then(|| quote! { ..::std::default::Default::default() });
                quote! { #target { #(#names: #values,)* #rest } }
            }
            Instantiation::Ctor => quote! { #target::new(#(#values),*) },
            Instantiation::Factory(factory) => quote! { #target::#factory(#(#values),*) },
            Instantiation::Custom => quote! { self.builder_hooks.create_instance(self) },
        }
    }
}

impl Property {
    fn read(field: Ident, ty: &Type, nested: bool) -> syn::Result<Self> {
        let (value, optional) = match arguments(ty, "Option").as_deref() {
            Some([inner]) => ((*inner).clone(), true),
            _ => (ty.clone(), false),
        };
        let kind = if let Some([item]) = arguments(&value, "Vec").as_deref() {
            Kind::List {
                item: Box::new((*item).clone()),
            }
        } else if let Some([key, item]) = arguments(&value, "HashMap").as_deref() {
            Kind::Map {
                key: Box::new((*key).clone()),
                value: Box::new((*item).clone()),
            }
        } else {
            Kind::Value
        };
        let item_builder = if nested {
            let item = match &kind {
                Kind::List { item } => item,
                Kind::Map { value, .. } => value,
                Kind::Value => {
                    return Err(Error::new(
                        field.span(),
                        "#[builder(nested)] takes a Vec or a HashMap",
                    ));
                }
            };
            Some(builder_of(item)?)
        } else {
            None
        };
        Ok(Self {
            field,
            value,
            optional,
            kind,
            item_builder,
        })
    }

    /// The singular of the name, for the methods that add one item: `tags` gives `tag`. A name that does not end
    /// with an s has none, and its collection no such methods, as in C#.
    fn singular(&self) -> Option<Ident> {
        let name = self.field.to_string();
        name.strip_suffix('s')
            .filter(|singular| !singular.is_empty())
            .map(|singular| Ident::new(singular, self.field.span()))
    }

    fn built(&self) -> Ident {
        format_ident!("{}_built", self.field)
    }

    fn items_builder(&self) -> Ident {
        format_ident!("{}_builder", self.field)
    }

    /// The type of the builder of the whole collection, for a nested property.
    fn collection_builder(&self) -> Option<Tokens> {
        let item_builder = self.item_builder.as_ref()?;
        Some(match &self.kind {
            Kind::List { item } => quote! { ::builder::ListBuilder<#item, #item_builder> },
            Kind::Map { key, value } => {
                quote! { ::builder::NestedDictionaryBuilder<#key, #value, #item_builder> }
            }
            Kind::Value => unreachable!("a nested property is a collection"),
        })
    }

    fn fields(&self) -> Tokens {
        let field = &self.field;
        let value = &self.value;
        let nested = self.collection_builder().map(|collection| {
            let items_builder = self.items_builder();
            let built = self.built();
            quote! {
                #items_builder: ::std::option::Option<#collection>,
                #built: ::std::sync::Mutex<::std::option::Option<#value>>,
            }
        });
        quote! {
            #field: ::std::option::Option<#value>,
            #nested
        }
    }

    fn start(&self) -> Tokens {
        let field = &self.field;
        let nested = self.item_builder.as_ref().map(|_| {
            let items_builder = self.items_builder();
            let built = self.built();
            quote! {
                #items_builder: ::std::option::Option::None,
                #built: ::std::sync::Mutex::new(::std::option::Option::None),
            }
        });
        quote! {
            #field: ::std::option::Option::None,
            #nested
        }
    }

    fn getter(&self) -> Tokens {
        let field = &self.field;
        let value = &self.value;
        let doc = format!("The {field} that the builder was given, or that it built.");
        let read = if self.item_builder.is_some() {
            let built = self.built();
            quote! {
                self.#built
                    .lock()
                    .unwrap_or_else(::std::sync::PoisonError::into_inner)
                    .clone()
                    .or_else(|| self.#field.clone())
            }
        } else {
            quote! { self.#field.clone() }
        };
        quote! {
            #[doc = #doc]
            pub fn #field(&self) -> ::std::option::Option<#value> {
                #read
            }
        }
    }

    fn setters(&self) -> Tokens {
        let field = &self.field;
        let value = &self.value;
        let with = format_ident!("with_{}", field);
        let set = quote! {
            /// Sets the property.
            pub fn #with(&mut self, value: impl ::std::convert::Into<#value>) -> &mut Self {
                self.#field = ::std::option::Option::Some(value.into());
                self
            }
        };
        let all = self.with_all_configured();
        let Some(singular) = self.singular() else {
            return quote! { #set #all };
        };
        let with_one = format_ident!("with_{}", singular);
        let with_one_configured = format_ident!("with_{}_configured", singular);
        let items_builder = self.items_builder();
        let one = match (&self.kind, &self.item_builder) {
            (Kind::Value, _) => Tokens::new(),
            (Kind::List { item }, None) => quote! {
                /// Adds an item.
                pub fn #with_one(&mut self, value: impl ::std::convert::Into<#item>) -> &mut Self {
                    self.#field.get_or_insert_with(::std::default::Default::default).push(value.into());
                    self
                }
            },
            (Kind::Map { key, value: item }, None) => quote! {
                /// Sets an entry.
                pub fn #with_one(
                    &mut self,
                    key: impl ::std::convert::Into<#key>,
                    value: impl ::std::convert::Into<#item>,
                ) -> &mut Self {
                    self.#field
                        .get_or_insert_with(::std::default::Default::default)
                        .insert(key.into(), value.into());
                    self
                }
            },
            (Kind::List { item }, Some(item_builder)) => quote! {
                /// Adds an item, before the built ones.
                pub fn #with_one(&mut self, value: impl ::std::convert::Into<#item>) -> &mut Self {
                    self.#items_builder.get_or_insert_with(::builder::ListBuilder::new).add(value.into());
                    self
                }

                /// Adds an item that a new builder builds, which the function configures.
                pub fn #with_one_configured(
                    &mut self,
                    configure: impl ::std::ops::FnOnce(&mut #item_builder),
                ) -> &mut Self {
                    self.#items_builder
                        .get_or_insert_with(::builder::ListBuilder::new)
                        .add_configured(configure);
                    self
                }
            },
            (Kind::Map { key, .. }, Some(item_builder)) => quote! {
                /// Sets an entry that a new builder builds, which the function configures.
                pub fn #with_one(
                    &mut self,
                    key: impl ::std::convert::Into<#key>,
                    configure: impl ::std::ops::FnOnce(&mut #item_builder),
                ) -> &mut Self {
                    let mut value = <#item_builder as ::std::default::Default>::default();
                    configure(&mut value);
                    self.#items_builder
                        .get_or_insert_with(::builder::NestedDictionaryBuilder::new)
                        .with_builder(key.into(), value);
                    self
                }
            },
        };
        quote! { #set #all #one }
    }

    /// The method that sets the whole collection with a collection builder, which the function configures.
    fn with_all_configured(&self) -> Tokens {
        let field = &self.field;
        let with_all_configured = format_ident!("with_{}_configured", field);
        let items_builder = self.items_builder();
        match (&self.kind, self.collection_builder()) {
            (Kind::Value | Kind::List { .. }, None) => Tokens::new(),
            (Kind::Map { key, value }, None) => quote! {
                /// Sets the entries that the function gives a dictionary builder.
                pub fn #with_all_configured(
                    &mut self,
                    configure: impl ::std::ops::FnOnce(&mut ::builder::DictionaryBuilder<#key, #value>),
                ) -> &mut Self {
                    let mut entries = ::builder::DictionaryBuilder::new();
                    configure(&mut entries);
                    self.#field = ::std::option::Option::Some(entries.build());
                    self
                }
            },
            (_, Some(collection)) => quote! {
                /// Replaces the items added before with the ones that the function gives a collection builder.
                pub fn #with_all_configured(
                    &mut self,
                    configure: impl ::std::ops::FnOnce(&mut #collection),
                ) -> &mut Self {
                    let mut items = <#collection>::new();
                    configure(&mut items);
                    self.#items_builder = ::std::option::Option::Some(items);
                    self
                }
            },
        }
    }

    fn hooks(&self) -> Tokens {
        let value = &self.value;
        let validate = format_ident!("validate_{}", self.field);
        let doc = format!("The errors of the {}, or None.", self.field);
        let items = match &self.kind {
            Kind::List { item } => {
                let validate_item = format_ident!("validate_{}_item", self.field);
                let doc = format!("The errors of an item of the {}, or None.", self.field);
                quote! {
                    #[doc = #doc]
                    fn #validate_item(
                        &self,
                        _item: &#item,
                        _index: usize,
                    ) -> ::std::option::Option<::std::vec::Vec<::builder::BuildError>> {
                        ::std::option::Option::None
                    }
                }
            }
            _ => Tokens::new(),
        };
        quote! {
            #[doc = #doc]
            fn #validate(
                &self,
                _value: ::std::option::Option<&#value>,
            ) -> ::std::option::Option<::std::vec::Vec<::builder::BuildError>> {
                ::std::option::Option::None
            }
            #items
        }
    }

    fn validation(&self) -> Tokens {
        let field = &self.field;
        let name = field.to_string();
        let validate = format_ident!("validate_{}", field);
        let items = match &self.kind {
            Kind::List { .. } => {
                let validate_item = format_ident!("validate_{}_item", field);
                quote! {
                    if let ::std::option::Option::Some(items) = &self.#field {
                        for (index, item) in items.iter().enumerate() {
                            let member = ::builder::MemberName::new(format!("{}[{}]", #name, index), Self::TYPE_NAME);
                            for error in self.builder_hooks.#validate_item(item, index).into_iter().flatten() {
                                validation.add_error(&member, error);
                            }
                        }
                    }
                }
            }
            _ => Tokens::new(),
        };
        quote! {
            let member = ::builder::MemberName::new(#name, Self::TYPE_NAME);
            for error in self.builder_hooks.#validate(self.#field.as_ref()).into_iter().flatten() {
                validation.add_error(&member, error);
            }
            #items
        }
    }

    fn deferred_build(&self) -> Tokens {
        if self.item_builder.is_none() {
            return Tokens::new();
        }
        let items_builder = self.items_builder();
        let built = self.built();
        quote! {
            if let ::std::option::Option::Some(items) = &self.#items_builder {
                let items = items.build_async(visited_objects, cancellation_token).await;
                *self.#built.lock().unwrap_or_else(::std::sync::PoisonError::into_inner) =
                    ::std::option::Option::Some(items);
            }
        }
    }

    /// The value that the object gets: the property, or its default when the field is no option.
    fn instance_value(&self) -> Tokens {
        let field = &self.field;
        if self.optional {
            quote! { self.#field() }
        } else {
            quote! { self.#field().unwrap_or_default() }
        }
    }
}

/// The type arguments of a type named so, such as the item of `Vec<T>`, or None for another type.
fn arguments<'a>(ty: &'a Type, name: &str) -> Option<Vec<&'a Type>> {
    let Type::Path(TypePath { qself: None, path }) = ty else {
        return None;
    };
    let segment = path.segments.last()?;
    if segment.ident != name {
        return None;
    }
    let PathArguments::AngleBracketed(arguments) = &segment.arguments else {
        return None;
    };
    Some(
        arguments
            .args
            .iter()
            .filter_map(|argument| match argument {
                GenericArgument::Type(ty) => Some(ty),
                _ => None,
            })
            .collect(),
    )
}

/// The builder of a type that derives `Builder`: `OrderLineBuilder` for `OrderLine`, in the same module.
fn builder_of(item: &Type) -> syn::Result<Type> {
    let Type::Path(TypePath { qself: None, path }) = item else {
        return Err(Error::new(
            item.span(),
            "a nested item is a struct that derives Builder",
        ));
    };
    let mut path = path.clone();
    let last = path.segments.last_mut().expect("a path has a segment");
    last.ident = format_ident!("{}Builder", last.ident);
    Ok(Type::Path(TypePath { qself: None, path }))
}
