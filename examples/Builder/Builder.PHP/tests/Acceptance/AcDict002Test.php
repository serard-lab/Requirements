<?php

declare(strict_types=1);

namespace Builder\Tests\Acceptance;

use Builder\Requirements\Ids;
use Builder\Tests\Item;
use Builder\Tests\ItemBuilder;
use Builder\Tests\Samples as S;
use Builder\VisitedObjects;
use PHPUnit\Framework\Attributes\Test;
use PHPUnit\Framework\Attributes\TestDox;
use PHPUnit\Framework\TestCase;

final class AcDict002Test extends TestCase
{
    #[Test]
    #[TestDox(Ids::AC_DICT_002->value)]
    public function check(): void
    {
        $ac = Ids::AC_DICT_002;
        $direct = new Item('direct');
        $named = static fn(string $name): \Closure => static fn(ItemBuilder $item): ItemBuilder => $item->withName($name);
        $builder = S::itemDictionary();
        S::expectThat($ac, $builder->with('value', $direct) === $builder);
        S::expectThat($ac, $builder->withConfigured('configured', $named('configured')) === $builder);
        S::expectThat($ac, $builder->withBuilder('builder', new ItemBuilder()->withName('builder')) === $builder);
        $built = $builder->buildAsync(new VisitedObjects())->await();
        S::expectThat($ac, count($built) === 3 && $built['value'] === $direct);
        S::expectThat($ac, $built['configured']->name === 'configured' && $built['builder']->name === 'builder');
        S::expectThat($ac, S::itemDictionary()->buildAsync(new VisitedObjects())->await() === []);

        // The last entry of a key wins, whatever its kind.
        $overridden = S::itemDictionary()
            ->withConfigured('a', $named('built'))
            ->with('a', $direct)
            ->with('b', $direct)
            ->withConfigured('b', $named('built'))
            ->with('c', $direct)
            ->withBuilder('c', new ItemBuilder()->withName('builder'))
            ->buildAsync(new VisitedObjects())
            ->await();
        S::expectThat($ac, $overridden['a'] === $direct && $overridden['b']->name === 'built' && $overridden['c']->name === 'builder');
    }
}
