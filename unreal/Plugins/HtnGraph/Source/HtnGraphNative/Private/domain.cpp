#include "htn/domain.hpp"

#include <unordered_set>
#include <utility>

#include "htn/text.hpp"

namespace htn {
namespace {

std::string quoted(std::string_view text) { return std::string("'").append(text).append("'"); }

// C# StableId.RequireTaskId: the trimmed ID, or the problem naming the ID as given.
bool require_task_id(std::string_view id, std::string& out, std::vector<std::string>& problems) {
    const std::string_view trimmed = trim_whitespace(id);
    if (!StableId::is_valid_task_id(trimmed)) {
        problems.push_back("Invalid task ID " + quoted(id)
                           + ": expected lowercase letters, digits and underscores, segments separated by '/'");
        return false;
    }
    out.assign(trimmed);
    return true;
}

bool require_method_id(std::string_view id, std::string& out, std::vector<std::string>& problems) {
    const std::string_view trimmed = trim_whitespace(id);
    if (!StableId::is_valid_method_id(trimmed)) {
        problems.push_back("Invalid method ID " + quoted(id)
                           + ": expected compound.method in lowercase letters, digits and underscores");
        return false;
    }
    out.assign(trimmed);
    return true;
}

bool require_domain_id(std::string_view id, std::string& out, std::vector<std::string>& problems) {
    const std::string_view trimmed = trim_whitespace(id);
    if (!StableId::is_valid_segment(trimmed)) {
        problems.push_back("Invalid domain ID " + quoted(id)
                           + ": expected one segment of lowercase letters, digits and underscores");
        return false;
    }
    out.assign(trimmed);
    return true;
}

// C# StableId.RequireName: the trimmed name, or "Blank name for <kind> '<id>'".
bool require_name(std::string_view name, std::string_view kind, std::string_view id, std::string& out,
                  std::vector<std::string>& problems) {
    const std::string_view trimmed = trim_whitespace(name);
    if (trimmed.empty()) {
        problems.push_back(std::string("Blank name for ").append(kind).append(" ") + quoted(id));
        return false;
    }
    out.assign(trimmed);
    return true;
}

bool in_range(int32_t index, std::size_t size) { return index >= 0 && static_cast<std::size_t>(index) < size; }

// Every index of the definition names an element of it.
bool is_well_formed(const DomainDefinition& d) {
    const auto all_in = [](const std::vector<int32_t>& indices, std::size_t size) {
        for (const int32_t index : indices) {
            if (!in_range(index, size)) {
                return false;
            }
        }
        return true;
    };
    if (!all_in(d.constraint_library, d.constraints.size()) || !all_in(d.effect_set_library, d.effect_sets.size())
        || !all_in(d.declared, d.compounds.size())) {
        return false;
    }
    for (const PrimitiveDefinition& p : d.primitives) {
        if (!all_in(p.preconditions, d.constraints.size()) || !all_in(p.effect_sets, d.effect_sets.size())) {
            return false;
        }
    }
    for (const MethodDefinition& m : d.methods) {
        if (!all_in(m.preconditions, d.constraints.size()) || !all_in(m.invariants, d.constraints.size())) {
            return false;
        }
        for (const TaskRef& t : m.subtasks) {
            const std::size_t size = t.kind == TaskKind::Primitive ? d.primitives.size() : d.compounds.size();
            if ((t.kind != TaskKind::Primitive && t.kind != TaskKind::Compound) || !in_range(t.index, size)) {
                return false;
            }
        }
    }
    for (const CompoundDefinition& c : d.compounds) {
        if (!all_in(c.methods, d.methods.size())) {
            return false;
        }
    }
    return true;
}

// C# Domain.NamedCollector: keeps the first item of each name; a different item under a taken name is a problem.
template <typename Item>
class NamedCollector {
public:
    NamedCollector(const std::vector<Item>& items, const char* plural) : items_(items), plural_(plural) {}

    void add(int32_t index, std::vector<std::string>& problems) {
        const std::string& name = items_[static_cast<std::size_t>(index)].name();
        const auto found = by_name_.find(name);
        if (found != by_name_.end()) {
            if (found->second != index
                && !items_[static_cast<std::size_t>(found->second)].equals(items_[static_cast<std::size_t>(index)])) {
                problems.push_back(std::string("Two different ").append(plural_).append(" named ") + quoted(name));
            }
            return;
        }
        by_name_.emplace(name, index);
        order_.push_back(index);
    }

    void add_all(const std::vector<int32_t>& indices, std::vector<std::string>& problems) {
        for (const int32_t index : indices) {
            add(index, problems);
        }
    }

    const std::vector<int32_t>& order() const { return order_; }

private:
    const std::vector<Item>& items_;
    const char* plural_;
    std::unordered_map<std::string, int32_t> by_name_;
    std::vector<int32_t> order_;
};

template <typename Task>
void index_tasks(const std::vector<Task>& tasks, std::unordered_map<std::string, int32_t>& by_id, const char* kind,
                 std::vector<std::string>& problems) {
    for (std::size_t i = 0; i < tasks.size(); ++i) {
        if (!by_id.emplace(tasks[i].id, static_cast<int32_t>(i)).second) {
            problems.push_back(std::string("Duplicate ").append(kind).append(" ID ") + quoted(tasks[i].id));
        }
    }
}

Status not_found(ErrorInfo& error, std::string_view domain, const char* kind, std::string_view id) {
    error = ErrorInfo{};
    error.code = Status::NotFound;
    error.message.append("Domain ")
        .append(quoted(domain))
        .append(" has no ")
        .append(kind)
        .append(" ")
        .append(quoted(id));
    return Status::NotFound;
}

int32_t find_in(const std::unordered_map<std::string, int32_t>& map, std::string_view id) {
    const auto found = map.find(std::string(id));
    return found == map.end() ? -1 : found->second;
}

}  // namespace

std::string format_problems(std::span<const std::string> problems) {
    std::string text("Domain definition is invalid:\n- ");
    for (std::size_t i = 0; i < problems.size(); ++i) {
        if (i > 0) {
            text.append("\n- ");
        }
        text.append(problems[i]);
    }
    return text;
}

Domain::Domain() = default;

Domain::~Domain() = default;

Status Domain::create(DomainDefinition definition, std::unique_ptr<Domain>& out, std::vector<std::string>& problems) {
    problems.clear();
    if (!is_well_formed(definition)) {
        return Status::Argument;
    }
    DomainDefinition& d = definition;
    // The checks the C# objects make when they are created, each failing alone.
    std::vector<PrimitiveTask> primitive_objects(d.primitives.size());
    for (std::size_t i = 0; i < d.primitives.size(); ++i) {
        const PrimitiveDefinition& p = d.primitives[i];
        PrimitiveTask& task = primitive_objects[i];
        if (!require_task_id(p.id, task.id, problems)
            || !require_name(p.name, "primitive", task.id, task.name, problems)) {
            return Status::Definition;
        }
        if (p.action_id.has_value()) {
            const std::string_view action = trim_whitespace(*p.action_id);
            if (action.empty()) {
                problems.push_back("Blank action ID for primitive " + quoted(task.id));
                return Status::Definition;
            }
            task.has_action = true;
            task.action_id.assign(action);
        }
    }
    std::vector<CompoundTask> compound_objects(d.compounds.size());
    for (std::size_t i = 0; i < d.compounds.size(); ++i) {
        CompoundTask& task = compound_objects[i];
        if (!require_task_id(d.compounds[i].id, task.id, problems)
            || !require_name(d.compounds[i].name, "compound", task.id, task.name, problems)) {
            return Status::Definition;
        }
        task.is_behavior = d.compounds[i].is_behavior;
    }
    std::vector<Method> method_objects(d.methods.size());
    for (std::size_t i = 0; i < d.methods.size(); ++i) {
        Method& method = method_objects[i];
        if (!require_method_id(d.methods[i].id, method.id, problems)
            || !require_name(d.methods[i].name, "method", method.id, method.name, problems)) {
            return Status::Definition;
        }
    }
    for (std::size_t i = 0; i < d.compounds.size(); ++i) {
        std::unordered_set<std::string> ids;
        for (const int32_t m : d.compounds[i].methods) {
            const std::string& id = method_objects[static_cast<std::size_t>(m)].id;
            if (!ids.insert(id).second) {
                problems.push_back("Duplicate method ID " + quoted(id) + " in compound "
                                   + quoted(compound_objects[i].id));
                return Status::Definition;
            }
        }
    }
    auto domain = std::unique_ptr<Domain>(new Domain());
    if (!require_domain_id(d.id, domain->id_, problems)
        || !require_name(d.name, "domain", domain->id_, domain->name_, problems)) {
        return Status::Definition;
    }

    // Discovery: the declared compounds, then breadth-first through methods and subtasks.
    std::vector<int32_t> compound_order;
    std::vector<int32_t> primitive_order;
    std::vector<int32_t> compound_index(d.compounds.size(), -1);
    std::vector<int32_t> primitive_index(d.primitives.size(), -1);
    for (const int32_t c : d.declared) {
        if (compound_index[static_cast<std::size_t>(c)] < 0) {
            compound_index[static_cast<std::size_t>(c)] = static_cast<int32_t>(compound_order.size());
            compound_order.push_back(c);
        }
    }
    for (std::size_t k = 0; k < compound_order.size(); ++k) {
        for (const int32_t m : d.compounds[static_cast<std::size_t>(compound_order[k])].methods) {
            for (const TaskRef& subtask : d.methods[static_cast<std::size_t>(m)].subtasks) {
                std::vector<int32_t>& index = subtask.kind == TaskKind::Compound ? compound_index : primitive_index;
                std::vector<int32_t>& order = subtask.kind == TaskKind::Compound ? compound_order : primitive_order;
                if (index[static_cast<std::size_t>(subtask.index)] < 0) {
                    index[static_cast<std::size_t>(subtask.index)] = static_cast<int32_t>(order.size());
                    order.push_back(subtask.index);
                }
            }
        }
    }
    std::vector<int32_t> method_order;
    std::vector<int32_t> owner(d.methods.size(), -1);
    for (std::size_t k = 0; k < compound_order.size(); ++k) {
        for (const int32_t m : d.compounds[static_cast<std::size_t>(compound_order[k])].methods) {
            method_order.push_back(m);
            if (owner[static_cast<std::size_t>(m)] < 0) {
                owner[static_cast<std::size_t>(m)] = static_cast<int32_t>(k);
            }
        }
    }

    for (const int32_t c : compound_order) {
        domain->compounds_.push_back(compound_objects[static_cast<std::size_t>(c)]);
    }
    for (const int32_t p : primitive_order) {
        domain->primitives_.push_back(primitive_objects[static_cast<std::size_t>(p)]);
    }
    for (const int32_t m : method_order) {
        domain->methods_.push_back(method_objects[static_cast<std::size_t>(m)]);
    }
    index_tasks(domain->compounds_, domain->compounds_by_id_, "compound", problems);
    index_tasks(domain->primitives_, domain->primitives_by_id_, "primitive", problems);
    for (std::size_t i = 0; i < domain->methods_.size(); ++i) {
        if (!domain->methods_by_id_.emplace(domain->methods_[i].id, static_cast<int32_t>(i)).second) {
            problems.push_back("Duplicate method ID " + quoted(domain->methods_[i].id));
        }
    }

    NamedCollector<Constraint> constraints(d.constraints, "constraints");
    constraints.add_all(d.constraint_library, problems);
    for (const int32_t m : method_order) {
        constraints.add_all(d.methods[static_cast<std::size_t>(m)].preconditions, problems);
        constraints.add_all(d.methods[static_cast<std::size_t>(m)].invariants, problems);
    }
    for (const int32_t p : primitive_order) {
        constraints.add_all(d.primitives[static_cast<std::size_t>(p)].preconditions, problems);
    }
    NamedCollector<EffectSet> effect_sets(d.effect_sets, "effect sets");
    effect_sets.add_all(d.effect_set_library, problems);
    for (const int32_t p : primitive_order) {
        effect_sets.add_all(d.primitives[static_cast<std::size_t>(p)].effect_sets, problems);
    }
    if (!problems.empty()) {
        return Status::Definition;
    }

    ErrorInfo ignored;
    for (const int32_t c : constraints.order()) {
        ConstraintId id = -1;
        domain->constraints_.add(d.constraints[static_cast<std::size_t>(c)], id, ignored);
    }
    for (const int32_t e : effect_sets.order()) {
        EffectSetId id = -1;
        domain->effect_sets_.add(d.effect_sets[static_cast<std::size_t>(e)], id, ignored);
    }
    const auto constraint_ids = [&](const std::vector<int32_t>& objects) {
        std::vector<ConstraintId> ids;
        ids.reserve(objects.size());
        for (const int32_t object : objects) {
            ids.push_back(domain->constraints_.find(d.constraints[static_cast<std::size_t>(object)].name()));
        }
        return ids;
    };
    for (std::size_t k = 0; k < compound_order.size(); ++k) {
        CompoundTask& compound = domain->compounds_[k];
        compound.methods.clear();
        for (const int32_t m : d.compounds[static_cast<std::size_t>(compound_order[k])].methods) {
            compound.methods.push_back(domain->methods_by_id_[method_objects[static_cast<std::size_t>(m)].id]);
        }
    }
    for (std::size_t k = 0; k < method_order.size(); ++k) {
        const MethodDefinition& source = d.methods[static_cast<std::size_t>(method_order[k])];
        Method& method = domain->methods_[k];
        method.compound = owner[static_cast<std::size_t>(method_order[k])];
        method.preconditions = constraint_ids(source.preconditions);
        method.invariants = constraint_ids(source.invariants);
        for (const TaskRef& subtask : source.subtasks) {
            const std::vector<int32_t>& index = subtask.kind == TaskKind::Compound ? compound_index : primitive_index;
            method.subtasks.push_back(TaskRef{subtask.kind, index[static_cast<std::size_t>(subtask.index)]});
        }
    }
    for (std::size_t k = 0; k < primitive_order.size(); ++k) {
        const PrimitiveDefinition& source = d.primitives[static_cast<std::size_t>(primitive_order[k])];
        PrimitiveTask& primitive = domain->primitives_[k];
        primitive.preconditions = constraint_ids(source.preconditions);
        for (const int32_t object : source.effect_sets) {
            primitive.effect_sets.push_back(
                domain->effect_sets_.find(d.effect_sets[static_cast<std::size_t>(object)].name()));
        }
    }
    domain->symbols_ = std::move(d.symbols);
    out = std::move(domain);
    return Status::Ok;
}

bool Domain::is_task(TaskRef task) const {
    if (task.kind == TaskKind::Primitive) {
        return in_range(task.index, primitives_.size());
    }
    return task.kind == TaskKind::Compound && in_range(task.index, compounds_.size());
}

const std::string& Domain::task_id(TaskRef task) const {
    return task.kind == TaskKind::Primitive ? primitive(task.index).id : compound(task.index).id;
}

int32_t Domain::find_compound(std::string_view id) const { return find_in(compounds_by_id_, id); }

int32_t Domain::find_primitive(std::string_view id) const { return find_in(primitives_by_id_, id); }

int32_t Domain::find_method(std::string_view id) const { return find_in(methods_by_id_, id); }

Status Domain::get_compound(std::string_view id, int32_t& out, ErrorInfo& error) const {
    out = find_compound(id);
    return out >= 0 ? Status::Ok : not_found(error, id_, "compound", id);
}

Status Domain::get_primitive(std::string_view id, int32_t& out, ErrorInfo& error) const {
    out = find_primitive(id);
    return out >= 0 ? Status::Ok : not_found(error, id_, "primitive", id);
}

Status Domain::get_method(std::string_view id, int32_t& out, ErrorInfo& error) const {
    out = find_method(id);
    return out >= 0 ? Status::Ok : not_found(error, id_, "method", id);
}

Status Domain::primitive_preconditions_satisfied(int32_t primitive, const WorldState& state, void* context,
                                                 bool& satisfied, ErrorInfo& error) const {
    return are_satisfied(constraints_, this->primitive(primitive).preconditions, state, context, satisfied, error);
}

Status Domain::apply_planning_effects(int32_t primitive, WorldState& state, void* context, ErrorInfo& error) const {
    for (const EffectSetId id : this->primitive(primitive).effect_sets) {
        const Status status = effect_sets_.apply(id, state, context, error);
        if (status != Status::Ok) {
            return status;
        }
    }
    return Status::Ok;
}

Status Domain::apply_execution_effects(int32_t primitive, WorldState& state, void* context, ErrorInfo& error) const {
    for (const EffectSetId id : this->primitive(primitive).effect_sets) {
        if (!effect_sets_.at(id).applies_at_execution()) {
            continue;
        }
        const Status status = effect_sets_.apply(id, state, context, error);
        if (status != Status::Ok) {
            return status;
        }
    }
    return Status::Ok;
}

Status Domain::is_feasible(int32_t method, const WorldState& state, void* context, bool& feasible,
                           ErrorInfo& error) const {
    const Method& m = this->method(method);
    const Status status = are_satisfied(constraints_, m.preconditions, state, context, feasible, error);
    if (status != Status::Ok || !feasible) {
        return status;
    }
    return are_satisfied(constraints_, m.invariants, state, context, feasible, error);
}

Status Domain::are_invariants_satisfied(int32_t method, const WorldState& state, void* context, bool& satisfied,
                                        ErrorInfo& error) const {
    return are_satisfied(constraints_, this->method(method).invariants, state, context, satisfied, error);
}

Status Domain::collect_feasible_methods(int32_t compound, const WorldState& state, void* context,
                                        std::vector<int32_t>& out, ErrorInfo& error) const {
    out.clear();
    for (const int32_t m : this->compound(compound).methods) {
        bool feasible = false;
        const Status status = is_feasible(m, state, context, feasible, error);
        if (status != Status::Ok) {
            return status;
        }
        if (feasible) {
            out.push_back(m);
        }
    }
    return Status::Ok;
}

std::string Domain::to_string() const { return "Domain(" + id_ + ")"; }

}  // namespace htn
