// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using Server;

namespace Sanctuary;

internal abstract record WorkshopInput(Item Item, int Take, int Group)
{
    internal virtual void Consume(int amount) => Item.Consume(amount);

    internal static void ConsumeOnFailure(IEnumerable<WorkshopInput> inputs)
    {
        // Round once per recipe ingredient, even when it spans several backpack stacks.
        foreach (var ingredient in inputs.GroupBy(input => input.Group))
        {
            int remaining = (ingredient.Sum(input => input.Take) + 1) / 2;
            foreach (var input in ingredient)
            {
                if (remaining == 0)
                    break;
                int amount = Math.Min(remaining, input.Take);
                input.Consume(amount);
                remaining -= amount;
            }
        }
    }
}
